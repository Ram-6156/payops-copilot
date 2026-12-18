using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using PayOps.Domain;
using PayOps.Infrastructure;

namespace PayOps.Copilot.Tools;

/// <summary>
/// The only tool that leads to a change, and it cannot make one: it writes a proposal that a person approves or rejects.
/// Not exposed over MCP.
/// </summary>
public class ActionTools(PayOpsDbContext db)
{
    public List<Guid> ProposalsCreated { get; } = [];

    [Description("Proposes retrying one failed payout. A person must approve it before anything happens. Refused for INVALID_ACCOUNT and INSUFFICIENT_BALANCE, which a retry cannot fix.")]
    public async Task<object> ProposePayoutRetry(
        [Description("The payout id (GUID) from MerchantOverview.")] string payoutId,
        [Description("One sentence: why the retry should work now.")] string reason)
    {
        if (!Guid.TryParse(payoutId, out var id)) return new { error = "payoutId must be a GUID." };
        var payout = await db.Payouts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
        if (payout is null) return new { error = $"No payout {id}." };
        if (payout.Status != PayoutStatus.Failed) return new { error = $"Payout is {payout.Status}, only Failed payouts can be retried." };
        if (payout.ErrorCode is ErrorCodes.InvalidAccount or ErrorCodes.InsufficientBalance)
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
