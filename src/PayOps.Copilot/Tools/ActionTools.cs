using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using PayOps.Domain;
using PayOps.Infrastructure;
using PayOps.Infrastructure.Payments;

namespace PayOps.Copilot.Tools;

/// <summary>
/// The only tool that leads to a change, and it cannot make one: it writes a proposal that a person approves or rejects.
/// Not exposed over MCP.
/// </summary>
public class ActionTools(PayOpsDbContext db)
{
    public List<Guid> ProposalsCreated { get; } = [];

    [Description("Proposes a retry for every failed payout a retry could fix (for example GATEWAY_TIMEOUT) in the time window, in one call. " +
                 "Use this when asked to retry failed or timed-out payouts. Each proposal waits for a person to approve it.")]
    public async Task<object> ProposeRetriesForFailedPayouts(
        [Description("How many hours back to look (1-720). Default 168 = 7 days.")] int hoursBack = 168,
        [Description("One sentence: why the retries should work now.")] string reason = "Retryable failure; the gateway may have recovered.")
    {
        var from = DateTime.UtcNow.AddHours(-Math.Clamp(hoursBack, 1, 720));
        var candidates = (await db.Payouts.AsNoTracking()
                .Where(p => p.Status == PayoutStatus.Failed && p.CreatedAt >= from)
                .OrderByDescending(p => p.CreatedAt).Select(p => new { p.Id, p.ErrorCode, p.Amount, p.Attempts }).Take(100).ToListAsync())
            .Where(p => ErrorCodes.IsRetryable(p.ErrorCode)).Take(20).ToList();

        // Same checks as a single proposal (still Failed, retryable, not already waiting), one payout at a time.
        var before = ProposalsCreated.Count;
        foreach (var p in candidates) await ProposePayoutRetry(p.Id.ToString(), reason);

        var created = ProposalsCreated.Count - before;
        return new
        {
            proposed = created,
            alreadyWaiting = candidates.Count - created,
            totalAmount = candidates.Sum(p => p.Amount), // summed here because small models add up wrongly
            payoutIds = candidates.Select(p => p.Id),
            automaticRetriesUsedUp = candidates.Count(p => p.Attempts >= PayoutService.MaxAttempts),
            note = candidates.Count == 0 ? "No failed payouts a retry could fix in this window." : "Each proposal waits for a person to approve it. Payouts with automaticRetriesUsedUp will not be retried automatically again."
        };
    }

    [Description("Proposes retrying one failed payout. A person must approve it before anything happens. Refused for INVALID_ACCOUNT and INSUFFICIENT_BALANCE, which a retry cannot fix.")]
    public async Task<object> ProposePayoutRetry(
        [Description("The payout id (GUID) from PayoutRefundFailures.RetryablePayouts or MerchantOverview.")] string payoutId,
        [Description("One sentence: why the retry should work now.")] string reason)
    {
        if (!Guid.TryParse(payoutId, out var id)) return new { error = "payoutId must be a GUID." };
        var payout = await db.Payouts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
        if (payout is null) return new { error = $"No payout {id}." };
        if (payout.Status != PayoutStatus.Failed) return new { error = $"Payout is {payout.Status}, only Failed payouts can be retried." };
        if (!ErrorCodes.IsRetryable(payout.ErrorCode))
            return new { error = $"Not proposed: {payout.ErrorCode} will fail again. Fix the cause first (see runbooks)." };

        var existing = await db.ActionProposals.AsNoTracking().FirstOrDefaultAsync(p =>
            p.TargetId == id && p.ActionType == ProposalActions.RetryPayout && p.Status == ProposalStatus.PendingApproval);
        if (existing is not null) return new { proposalId = existing.Id, status = "already waiting for approval" };

        var proposal = new ActionProposal
        {
            Id = Guid.CreateVersion7(), ActionType = ProposalActions.RetryPayout, TargetId = id,
            Reason = reason.Length > 1000 ? reason[..1000] : reason, Status = ProposalStatus.PendingApproval, CreatedAt = DateTime.UtcNow
        };
        db.ActionProposals.Add(proposal);
        await db.SaveChangesAsync();
        ProposalsCreated.Add(proposal.Id);
        return new { proposalId = proposal.Id, status = "waiting for human approval" };
    }
}
