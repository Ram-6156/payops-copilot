using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using PayOps.Domain;
using PayOps.Infrastructure;
using PayOps.Infrastructure.Gateway;

namespace PayOps.Copilot.Tools;

/// <summary>
/// Read-only investigation tools. Every public method with a [Description] becomes a tool for the agent and the MCP server.
/// They return small summaries, not raw rows, so they fit a small model's context.
/// </summary>
public class OpsTools(PayOpsDbContext db)
{
    private const int MaxHours = 720;
    private const int BaselineHours = 168;

    #region Pay-in tools

    [Description("Finds hours where one payment provider had far more of one error code than normal. Call this first for questions about failing payments or spikes.")]
    public async Task<HotspotReport> FailureHotspots(
        [Description("How many hours back to look (1-720). Default 168 = 7 days.")] int hoursBack = 168)
    {
        var (from, now) = Window(hoursBack);
        var baselineFrom = now.AddHours(-Math.Max(hoursBack, BaselineHours));

        // shortcut: aggregates in memory (~50k small rows for 30 days); move to SQL GROUP BY date_trunc past ~1M rows.
        var rows = await db.Transactions.AsNoTracking()
            .Where(t => t.CreatedAt >= baselineFrom && t.Status != TransactionStatus.Pending)
            .Select(t => new { t.Provider, t.ErrorCode, t.CreatedAt })
            .ToListAsync();

        var baseline = rows.GroupBy(r => r.Provider).ToDictionary(g => g.Key, g => (
            Total: g.Count(),
            ByCode: g.Where(r => r.ErrorCode != null).GroupBy(r => r.ErrorCode!).ToDictionary(c => c.Key, c => c.Count())));

        var inWindow = rows.Where(r => r.CreatedAt >= from).ToList();
        var hotspots = inWindow
            .GroupBy(r => (r.Provider, Hour: TruncateToHour(r.CreatedAt)))
            .SelectMany(hour => hour.Where(r => r.ErrorCode != null).GroupBy(r => r.ErrorCode!).Select(code =>
            {
                var rate = (double)code.Count() / hour.Count();
                // Normal = every other hour, so a spike does not raise its own baseline. No other hours: nothing to compare with.
                var (total, byCode) = baseline[hour.Key.Provider];
                var otherPayments = total - hour.Count();
                var normal = otherPayments == 0 ? rate : (double)(byCode[code.Key] - code.Count()) / otherPayments;
                return new Hotspot(hour.Key.Provider.ToString(), hour.Key.Hour, code.Key, ErrorCodes.Describe(code.Key),
                    code.Count(), hour.Count(), Pct(rate), Pct(normal));
            }))
            .Where(h => h.Failures >= 10 && h.FailureRatePct >= 5 * h.NormalRatePct)
            .OrderByDescending(h => h.Failures).Take(10).ToList();

        var totals = inWindow.GroupBy(r => r.Provider).Select(g => new ProviderTotal(
            g.Key.ToString(), g.Count(), g.Count(r => r.ErrorCode != null), Pct((double)g.Count(r => r.ErrorCode != null) / g.Count()))).ToList();

        return new HotspotReport(from, now, totals, hotspots,
            hotspots.Count == 0 ? "No unusual failure spikes. Normal failures are customer-side (card declined, insufficient funds)." : null);
    }

    [Description("Lists incoming customer payments (not payouts) stuck in Pending (no final result from the gateway), grouped by provider and hour, and whether any webhook arrived for them.")]
    public async Task<StuckPendingReport> StuckPendingPayments(
        [Description("Only payments pending longer than this many minutes. Default 30.")] int olderThanMinutes = 30,
        [Description("How many hours back to look (1-720). Default 168 = 7 days.")] int hoursBack = 168)
    {
        var (from, now) = Window(hoursBack);
        var cutoff = now.AddMinutes(-Math.Max(olderThanMinutes, 1));
        var stuck = await db.Transactions.AsNoTracking()
            .Where(t => t.Status == TransactionStatus.Pending && t.CreatedAt >= from && t.CreatedAt < cutoff)
            .Select(t => new { t.Provider, t.CreatedAt, t.GatewayReference })
            .ToListAsync();

        var refs = stuck.Select(s => s.GatewayReference).ToList();
        var withWebhook = (await db.CallbackLogs.AsNoTracking().Where(c => refs.Contains(c.ReferenceId))
            .Select(c => c.ReferenceId).Distinct().ToListAsync()).ToHashSet();

        var groups = stuck.GroupBy(s => (s.Provider, Hour: TruncateToHour(s.CreatedAt)))
            .Select(g => new StuckGroup(g.Key.Provider.ToString(), g.Key.Hour, g.Count(), g.Count(s => withWebhook.Contains(s.GatewayReference))))
            .OrderByDescending(g => g.Payments).Take(15).ToList();

        // Totals first: a small model reading only the hourly groups tends to count rows instead of payments.
        var byProvider = stuck.GroupBy(s => s.Provider.ToString()).OrderByDescending(g => g.Count()).ToDictionary(g => g.Key, g => g.Count());
        return new StuckPendingReport(from, now, stuck.Count, byProvider, groups, stuck.Take(5).Select(s => s.GatewayReference).ToList(),
            "Payments with no webhook have no final result from the gateway: reconcile them with the gateway, never mark them failed.");
    }

    [Description("Counts duplicate webhook deliveries by provider and day, and checks whether any payment was applied twice.")]
    public async Task<DuplicateReport> DuplicateWebhooks(
        [Description("How many hours back to look (1-720). Default 168 = 7 days.")] int hoursBack = 168)
    {
        var (from, now) = Window(hoursBack);
        var dups = await db.CallbackLogs.AsNoTracking()
            .Where(c => c.IsDuplicate && c.ReceivedAt >= from)
            .Select(c => new { c.Provider, c.ReceivedAt, c.ReferenceId })
            .ToListAsync();

        var appliedTwice = await db.CallbackLogs.AsNoTracking()
            .Where(c => c.ReceivedAt >= from && c.SignatureValid && !c.IsDuplicate)
            .GroupBy(c => new { c.ReferenceId, c.EventType })
            .CountAsync(g => g.Count() > 1);

        var byDay = dups.GroupBy(d => (d.Provider, Day: d.ReceivedAt.Date))
            .Select(g => new DuplicateGroup(g.Key.Provider.ToString(), DateOnly.FromDateTime(g.Key.Day), g.Count(), g.Select(d => d.ReferenceId).Distinct().Count()))
            .OrderByDescending(g => g.Duplicates).Take(10).ToList();

        return new DuplicateReport(from, now, dups.Count, byDay, appliedTwice,
            "Duplicates are ignored by the webhook handler: a payment can only leave Pending once.");
    }

    #endregion

    #region Payout, merchant and lookup tools

    [Description("Failed payouts and failed refunds grouped by merchant and error code, plus RetryablePayouts: the ids of failed payouts " +
                 "a retry could fix. Use for questions about why payouts, settlements or refunds are failing. " +
                 "To retry payouts, call ProposeRetriesForFailedPayouts instead.")]
    public async Task<MoneyOutFailureReport> PayoutRefundFailures(
        [Description("How many hours back to look (1-720). Default 168 = 7 days.")] int hoursBack = 168)
    {
        var (from, now) = Window(hoursBack);
        var merchants = await db.Merchants.AsNoTracking().ToDictionaryAsync(m => m.Id, m => m.Name);

        var payouts = await db.Payouts.AsNoTracking()
            .Where(p => p.Status == PayoutStatus.Failed && p.CreatedAt >= from)
            .Select(p => new { p.Id, p.MerchantId, p.ErrorCode, p.Amount, p.Attempts, p.CreatedAt }).ToListAsync();
        var refunds = await db.Refunds.AsNoTracking()
            .Where(r => r.Status == RefundStatus.Failed && r.CreatedAt >= from)
            .Select(r => new { r.Transaction!.MerchantId, r.ErrorCode, r.Amount, r.CreatedAt }).ToListAsync();

        return new MoneyOutFailureReport(from, now,
            payouts.GroupBy(p => (p.MerchantId, p.ErrorCode))
                .Select(g => new FailureGroup(merchants[g.Key.MerchantId], g.Key.ErrorCode ?? "UNKNOWN", ErrorCodes.Describe(g.Key.ErrorCode),
                    g.Count(), g.Sum(p => p.Amount), g.Min(p => p.CreatedAt), g.Max(p => p.CreatedAt)))
                .OrderByDescending(g => g.Count).Take(10).ToList(),
            refunds.GroupBy(r => (r.MerchantId, r.ErrorCode))
                .Select(g => new FailureGroup(merchants[g.Key.MerchantId], g.Key.ErrorCode ?? "UNKNOWN", ErrorCodes.Describe(g.Key.ErrorCode),
                    g.Count(), g.Sum(r => r.Amount), g.Min(r => r.CreatedAt), g.Max(r => r.CreatedAt)))
                .OrderByDescending(g => g.Count).Take(10).ToList(),
            payouts.Where(p => ErrorCodes.IsRetryable(p.ErrorCode)).OrderByDescending(p => p.CreatedAt).Take(20)
                .Select(p => new RetryablePayout(p.Id, merchants[p.MerchantId], p.Amount, p.ErrorCode ?? "UNKNOWN", p.Attempts)).ToList(),
            // Small models stop after a lookup; naming the next call in the result is what gets them to make it.
            payouts.Any(p => ErrorCodes.IsRetryable(p.ErrorCode))
                ? $"If the user asked to retry these payouts, call ProposeRetriesForFailedPayouts with hoursBack={Math.Clamp(hoursBack, 1, 720)} now."
                : null);
    }

    [Description("Details for one merchant: whether its bank details (IFSC) are valid, settlement balance, recent payouts and refunds, and ids of recent failed payouts.")]
    public async Task<object> MerchantOverview(
        [Description("Merchant name or part of it, for example 'Kirana'.")] string merchantName,
        [Description("How many hours back to look (1-720). Default 336 = 14 days.")] int hoursBack = 336)
    {
        var (from, now) = Window(hoursBack);
        var all = await db.Merchants.AsNoTracking().ToListAsync();
        var m = all.FirstOrDefault(x => x.Name.Contains(merchantName.Trim(), StringComparison.OrdinalIgnoreCase));
        if (m is null) return new { error = $"No merchant matches '{merchantName}'.", knownMerchants = all.Select(x => x.Name) };

        var payouts = await db.Payouts.AsNoTracking().Where(p => p.MerchantId == m.Id && p.CreatedAt >= from)
            .Select(p => new { p.Id, p.Status, p.ErrorCode, p.Amount, p.Attempts, p.CreatedAt }).ToListAsync();
        var refunds = await db.Refunds.AsNoTracking().Where(r => r.Transaction!.MerchantId == m.Id && r.CreatedAt >= from)
            .Select(r => new { r.Status, r.ErrorCode }).ToListAsync();

        return new MerchantReport(m.Id, m.Name, MockGateway.IsValidIfsc(m.BeneficiaryIfsc), m.BeneficiaryIfsc, m.Balance, from, now,
            payouts.GroupBy(p => $"{p.Status} {p.ErrorCode}".Trim()).ToDictionary(g => g.Key, g => g.Count()),
            refunds.GroupBy(r => $"{r.Status} {r.ErrorCode}".Trim()).ToDictionary(g => g.Key, g => g.Count()),
            payouts.Where(p => p.Status == PayoutStatus.Failed).OrderByDescending(p => p.CreatedAt).Take(5)
                .Select(p => new FailedPayout(p.Id, p.Amount, p.ErrorCode, ErrorCodes.Describe(p.ErrorCode), p.Attempts, p.CreatedAt)).ToList());
    }

    [Description("Looks up one payment by its id or gateway reference (pay_..., pi_..., cf_...), with its webhooks and refunds.")]
    public async Task<object> GetPayment([Description("Payment id (GUID) or gateway reference.")] string idOrReference)
    {
        var key = idOrReference.Trim();
        var txn = Guid.TryParse(key, out var id)
            ? await db.Transactions.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id)
            : await db.Transactions.AsNoTracking().FirstOrDefaultAsync(t => t.GatewayReference == key);
        if (txn is null) return new { error = $"No payment found for '{key}'." };

        var webhooks = await db.CallbackLogs.AsNoTracking().Where(c => c.ReferenceId == txn.GatewayReference)
            .OrderBy(c => c.ReceivedAt).Select(c => new { c.EventType, c.ReceivedAt, c.SignatureValid, c.IsDuplicate }).ToListAsync();
        var refunds = await db.Refunds.AsNoTracking().Where(r => r.TransactionId == txn.Id)
            .Select(r => new { r.Id, r.Amount, r.Status, r.ErrorCode, r.CreatedAt }).ToListAsync();
        var merchant = await db.Merchants.AsNoTracking().Where(x => x.Id == txn.MerchantId).Select(x => x.Name).SingleAsync();

        return new
        {
            txn.Id, txn.GatewayReference, Provider = txn.Provider.ToString(), Merchant = merchant, txn.Amount, txn.Currency,
            Status = txn.Status.ToString(), txn.ErrorCode, txn.CreatedAt, txn.UpdatedAt, Webhooks = webhooks, Refunds = refunds
        };
    }

    #endregion

    #region Helpers

    /// <summary>The time window a tool looks at: from <paramref name="hoursBack"/> hours ago (clamped to 1-720) until now, in UTC.</summary>
    private static (DateTime From, DateTime Now) Window(int hoursBack)
    {
        var now = DateTime.UtcNow;
        return (now.AddHours(-Math.Clamp(hoursBack, 1, MaxHours)), now);
    }

    private static DateTime TruncateToHour(DateTime t) => new(t.Year, t.Month, t.Day, t.Hour, 0, 0, DateTimeKind.Utc);
    private static double Pct(double rate) => Math.Round(rate * 100, 1);

    #endregion
}

#region Tool result types (serialized to JSON for the model)

public record ProviderTotal(string Provider, int Payments, int Failed, double FailureRatePct);
public record Hotspot(string Provider, DateTime HourStartUtc, string ErrorCode, string Meaning, int Failures, int PaymentsInHour, double FailureRatePct, double NormalRatePct);
public record HotspotReport(DateTime FromUtc, DateTime ToUtc, List<ProviderTotal> Providers, List<Hotspot> Hotspots, string? Note);
public record StuckGroup(string Provider, DateTime HourStartUtc, int Payments, int WithAnyWebhook);
public record StuckPendingReport(DateTime FromUtc, DateTime ToUtc, int TotalStuck, Dictionary<string, int> StuckByProvider,
    List<StuckGroup> Groups, List<string> SampleReferences, string Note);
public record DuplicateGroup(string Provider, DateOnly Day, int Duplicates, int PaymentsAffected);
public record DuplicateReport(DateTime FromUtc, DateTime ToUtc, int TotalDuplicates, List<DuplicateGroup> ByDay, int PaymentsAppliedTwice, string Note);
public record FailureGroup(string Merchant, string ErrorCode, string Meaning, int Count, decimal TotalAmount, DateTime FirstUtc, DateTime LastUtc);
public record MoneyOutFailureReport(DateTime FromUtc, DateTime ToUtc, List<FailureGroup> Payouts, List<FailureGroup> Refunds,
    List<RetryablePayout> RetryablePayouts, string? NextStep);
public record RetryablePayout(Guid PayoutId, string Merchant, decimal Amount, string ErrorCode, int Attempts);
public record FailedPayout(Guid PayoutId, decimal Amount, string? ErrorCode, string Meaning, int Attempts, DateTime CreatedAt);
public record MerchantReport(int Id, string Name, bool IfscValid, string Ifsc, decimal Balance, DateTime FromUtc, DateTime ToUtc,
    Dictionary<string, int> Payouts, Dictionary<string, int> Refunds, List<FailedPayout> RecentFailedPayouts);

#endregion
