using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using PayOps.Copilot.Tools;
using PayOps.Domain;
using PayOps.Infrastructure;

namespace PayOps.Copilot;

/// <summary>
/// Scheduled triage: runs the same tools the copilot uses, keeps only what crosses a threshold,
/// and asks the model to summarise it. Detection is plain code; the model only writes the summary.
/// </summary>
public class TriageService(OpsTools ops, IChatClient chat, PayOpsDbContext db)
{
    public async Task<TriageReport> RunAsync(int hoursBack = 1, CancellationToken ct = default)
    {
        var hotspots = await ops.FailureHotspots(hoursBack);
        var stuck = await ops.StuckPendingPayments(30, hoursBack);
        var moneyOut = await ops.PayoutRefundFailures(hoursBack);

        var findings = new List<string>();
        findings.AddRange(hotspots.Hotspots.Select(h =>
            $"{h.Provider} {h.ErrorCode}: {h.Failures} of {h.PaymentsInHour} payments in the hour from {h.HourStartUtc:yyyy-MM-dd HH:mm} UTC ({h.FailureRatePct}% vs normal {h.NormalRatePct}%)"));
        findings.AddRange(stuck.Groups.Where(g => g.Payments >= 10 && g.WithAnyWebhook == 0).Select(g =>
            $"{g.Provider}: {g.Payments} payments stuck Pending with no webhook, hour from {g.HourStartUtc:yyyy-MM-dd HH:mm} UTC"));
        findings.AddRange(moneyOut.Payouts.Where(g => g.Count >= 3).Select(g =>
            $"Payouts for {g.Merchant} failing {g.ErrorCode}: {g.Count} since {g.FirstUtc:yyyy-MM-dd}"));
        findings.AddRange(moneyOut.Refunds.Where(g => g.Count >= 3).Select(g =>
            $"Refunds for {g.Merchant} failing {g.ErrorCode}: {g.Count} since {g.FirstUtc:yyyy-MM-dd}"));

        var summary = findings.Count == 0
            ? "No anomalies."
            : (await chat.GetResponseAsync(
                $"""
                 You write the on-call triage note for a payment platform. Using only these findings, write at most 5 bullets:
                 what is wrong, how many payments or merchants are affected, and the first thing to check. No preamble.

                 Findings:
                 {string.Join('\n', findings.Select(f => "- " + f))}
                 """, cancellationToken: ct)).Text;

        var report = new TriageReport
        {
            WindowStart = hotspots.FromUtc, WindowEnd = hotspots.ToUtc, FindingCount = findings.Count,
            Findings = JsonSerializer.Serialize(findings), Summary = summary, CreatedAt = DateTime.UtcNow
        };
        db.TriageReports.Add(report);
        await db.SaveChangesAsync(ct);
        return report;
    }

    public Task<List<TriageReport>> RecentAsync(int take = 20) =>
        db.TriageReports.AsNoTracking().OrderByDescending(r => r.CreatedAt).Take(Math.Clamp(take, 1, 100)).ToListAsync();
}
