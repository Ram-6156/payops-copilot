using Microsoft.EntityFrameworkCore;
using PayOps.Domain;
using PayOps.Infrastructure.Gateway;
using PayOps.Infrastructure.Payments;

namespace PayOps.Infrastructure.Seeding;

public record SeedSummary(int Merchants, int Transactions, int Payouts, int Refunds, int CallbackLogs);

/// <summary>
/// Fills an empty database with 30 days of realistic traffic plus planted incidents.
/// The incidents are the ground truth for the AI evals: see docs/seeded-incidents.md.
/// Same seed + same day = same data.
/// </summary>
public static class DataSeeder
{
    #region Incident ground truth (tests and docs/seeded-incidents.md rely on these)

    public const string BrokenIfscMerchant = "Kirana Mart";
    public const string LowBalanceMerchant = "Urban Threads";

    /// <summary>Incident windows, relative to today's midnight UTC.</summary>
    public static (DateTime From, DateTime To) RazorpayTimeoutSpike(DateTime today) => (today.AddDays(-3).AddHours(14), today.AddDays(-3).AddHours(15));
    public static (DateTime From, DateTime To) CashfreeCallbackOutage(DateTime today) => (today.AddDays(-1).AddHours(10), today.AddDays(-1).AddHours(12));
    public static (DateTime From, DateTime To) StripeDuplicateWebhooks(DateTime today) => (today.AddDays(-5), today.AddDays(-4));
    public static DateTime KiranaMartBankDetailsChanged(DateTime today) => today.AddDays(-7);
    public static DateTime UrbanThreadsRefundFailuresSince(DateTime today) => today.AddDays(-4);

    private static readonly string[] MerchantNames =
    [
        "Chai Point Express", "Sharma Electronics", BrokenIfscMerchant, "Green Basket Organics", "Blue Lotus Spa",
        "Metro Book House", LowBalanceMerchant, "Spice Route Kitchen", "PixelCraft Studios", "FitZone Gym",
        "Little Steps Toys", "Royal Rides Travels", "Daily Fresh Dairy", "TechNest Repairs", "Saffron Sweets",
        "Coastal Catch Seafood", "Zen Yoga Studio", "Campus Stationers", "Velvet Home Decor", "QuickFix Pharmacy"
    ];

    #endregion

    #region Entry point

    /// <summary>
    /// Seeds an empty database. Returns null and changes nothing if any merchant already exists.
    /// <paramref name="today"/> anchors the incident windows (default: today's midnight UTC).
    /// </summary>
    public static async Task<SeedSummary?> SeedAsync(PayOpsDbContext db, int transactionCount = 50_000, int seed = 42, DateTime? today = null)
    {
        if (await db.Merchants.AnyAsync()) return null;

        var day0 = today ?? DateTime.UtcNow.Date;
        var rng = new Random(seed);
        var gateway = new MockGateway(rng);
        db.ChangeTracker.AutoDetectChangesEnabled = false;

        var merchants = MerchantNames.Select((name, i) => new Merchant
        {
            Name = name,
            BeneficiaryAccount = $"50100{rng.Next(10_000_000, 99_999_999)}",
            BeneficiaryIfsc = name == BrokenIfscMerchant ? "PAYB12345" : $"PAYB0{i:D6}", // 9 chars: invalid IFSC
            Balance = name == LowBalanceMerchant ? 350m : rng.Next(200_000, 900_000)
        }).ToList();
        db.Merchants.AddRange(merchants);
        await db.SaveChangesAsync();

        var txns = BuildTransactions(rng, gateway, merchants, transactionCount, day0);
        var callbacks = BuildCallbacks(rng, txns, day0);
        var payouts = BuildPayouts(rng, merchants, day0);
        var refunds = BuildRefunds(rng, txns, merchants, day0);

        await InsertInBatches(db, txns);
        await InsertInBatches(db, callbacks);
        await InsertInBatches(db, payouts);
        await InsertInBatches(db, refunds);
        db.ChangeTracker.AutoDetectChangesEnabled = true;

        return new SeedSummary(merchants.Count, txns.Count, payouts.Count, refunds.Count, callbacks.Count);
    }

    #endregion

    #region Row builders

    private static List<Transaction> BuildTransactions(Random rng, MockGateway gateway, List<Merchant> merchants, int count, DateTime day0)
    {
        var spike = RazorpayTimeoutSpike(day0);
        var outage = CashfreeCallbackOutage(day0);
        var start = day0.AddDays(-30);

        // Normal traffic, plus extra volume inside the incident windows so they stand out in the data.
        var specs = Enumerable.Range(0, count)
            .Select(_ => (At: start.AddSeconds(rng.NextDouble() * 30 * 86_400), Provider: PickProvider(rng)))
            .Concat(Enumerable.Range(0, Math.Max(count / 125, 4)).Select(_ => (At: RandomIn(rng, spike), Provider: Provider.Razorpay)))
            .Concat(Enumerable.Range(0, Math.Max(count / 250, 4)).Select(_ => (At: RandomIn(rng, outage), Provider: Provider.Cashfree)))
            .OrderBy(s => s.At).ToList();

        var txns = new List<Transaction>(specs.Count);
        foreach (var (at, provider) in specs)
        {
            var status = TransactionStatus.Succeeded;
            string? error;

            if (provider == Provider.Cashfree && In(at, outage)) { status = TransactionStatus.Pending; error = null; }
            else if (provider == Provider.Razorpay && In(at, spike) && rng.NextDouble() < 0.45) error = ErrorCodes.GatewayTimeout;
            else if (rng.NextDouble() < 0.003) { status = TransactionStatus.Pending; error = null; } // background noise: lost callbacks
            else error = gateway.DecidePaymentOutcome();

            if (error is not null) status = TransactionStatus.Failed;
            txns.Add(new Transaction
            {
                Id = NewGuid(rng), MerchantId = merchants[rng.Next(merchants.Count)].Id,
                Amount = Math.Round((decimal)(99 + rng.NextDouble() * 24_900), 2), Provider = provider,
                Status = status, ErrorCode = error, GatewayReference = gateway.NewReference(provider),
                IdempotencyKey = $"seed-{txns.Count}", CreatedAt = at,
                UpdatedAt = status == TransactionStatus.Pending ? at : at.AddSeconds(2 + rng.Next(14))
            });
        }
        return txns;
    }

    private static List<CallbackLog> BuildCallbacks(Random rng, List<Transaction> txns, DateTime day0)
    {
        var duplicates = StripeDuplicateWebhooks(day0);
        var logs = new List<CallbackLog>(txns.Count + 1000);
        foreach (var t in txns.Where(t => t.Status != TransactionStatus.Pending))
        {
            var evt = t.Status == TransactionStatus.Succeeded ? CallbackPayload.Captured : CallbackPayload.Failed;
            var payload = new CallbackPayload(evt, t.GatewayReference, t.ErrorCode).ToJson();
            var copies = t.Provider == Provider.Stripe && In(t.CreatedAt, duplicates) ? 2 + rng.Next(2) : 1;
            for (var i = 0; i < copies; i++)
                logs.Add(new CallbackLog
                {
                    Provider = t.Provider, EventType = evt, ReferenceId = t.GatewayReference, Payload = payload,
                    SignatureValid = true, IsDuplicate = i > 0, ReceivedAt = t.UpdatedAt.AddSeconds(i * (30 + rng.Next(90)))
                });
        }
        return logs;
    }

    private static List<Payout> BuildPayouts(Random rng, List<Merchant> merchants, DateTime day0)
    {
        var ifscChanged = KiranaMartBankDetailsChanged(day0);
        var payouts = new List<Payout>();
        for (var d = 30; d >= 1; d--)
        foreach (var m in merchants)
        {
            var at = day0.AddDays(-d).AddHours(18).AddMinutes(rng.Next(60));
            var roll = rng.NextDouble();
            var (status, error, attempts) =
                m.Name == BrokenIfscMerchant && at >= ifscChanged ? (PayoutStatus.Failed, ErrorCodes.InvalidAccount, 1)
                : roll < 0.04 ? (PayoutStatus.Processed, (string?)null, 2)      // timed out once, retry succeeded
                : roll < 0.045 ? (PayoutStatus.Failed, ErrorCodes.GatewayTimeout, PayoutService.MaxAttempts) // retries exhausted
                : (PayoutStatus.Processed, null, 1);
            payouts.Add(new Payout
            {
                Id = NewGuid(rng), MerchantId = m.Id, Amount = rng.Next(5_000, 50_000), Status = status, ErrorCode = error,
                Attempts = attempts, IdempotencyKey = $"seed-payout-{m.Id}-{d}", CreatedAt = at, UpdatedAt = at.AddMinutes(attempts * 5)
            });
        }
        return payouts;
    }

    private static List<Refund> BuildRefunds(Random rng, List<Transaction> txns, List<Merchant> merchants, DateTime day0)
    {
        var lowBalanceId = merchants.Single(m => m.Name == LowBalanceMerchant).Id;
        var failingSince = UrbanThreadsRefundFailuresSince(day0);
        var refunds = new List<Refund>();
        foreach (var t in txns.Where(t => t.Status == TransactionStatus.Succeeded))
        {
            var lowBalanceWindow = t.MerchantId == lowBalanceId && t.CreatedAt >= failingSince;
            if (rng.NextDouble() >= (lowBalanceWindow ? 0.15 : 0.02)) continue;

            var amount = rng.NextDouble() < 0.7 ? t.Amount : Math.Round(t.Amount * 0.5m, 2);
            refunds.Add(new Refund
            {
                Id = NewGuid(rng), TransactionId = t.Id, Amount = amount, IdempotencyKey = $"seed-refund-{refunds.Count}",
                Status = lowBalanceWindow && amount > 350m ? RefundStatus.Failed : RefundStatus.Processed,
                ErrorCode = lowBalanceWindow && amount > 350m ? ErrorCodes.InsufficientBalance : null,
                CreatedAt = t.CreatedAt.AddHours(1 + rng.Next(48))
            });
        }
        // Refunds requested "in the future" relative to the seed day would look wrong.
        refunds.RemoveAll(r => r.CreatedAt > day0);
        return refunds;
    }

    #endregion

    #region Helpers

    /// <summary>Inserts in chunks and clears the change tracker between them, so 50k rows don't pile up in memory.</summary>
    private static async Task InsertInBatches<T>(PayOpsDbContext db, List<T> rows) where T : class
    {
        foreach (var chunk in rows.Chunk(5_000))
        {
            db.AddRange(chunk);
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
        }
    }

    private static Provider PickProvider(Random rng) => rng.NextDouble() switch
    {
        < 0.5 => Provider.Razorpay,
        < 0.75 => Provider.Stripe,
        _ => Provider.Cashfree
    };

    private static DateTime RandomIn(Random rng, (DateTime From, DateTime To) w) => w.From.AddSeconds(rng.NextDouble() * (w.To - w.From).TotalSeconds);
    private static bool In(DateTime at, (DateTime From, DateTime To) w) => at >= w.From && at < w.To;

    /// <summary>A GUID from the seeded random generator, so the same seed always produces the same ids.</summary>
    private static Guid NewGuid(Random rng)
    {
        Span<byte> b = stackalloc byte[16];
        rng.NextBytes(b);
        return new Guid(b);
    }

    #endregion
}
