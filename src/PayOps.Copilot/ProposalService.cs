using Microsoft.EntityFrameworkCore;
using PayOps.Domain;
using PayOps.Infrastructure;
using PayOps.Infrastructure.Payments;

namespace PayOps.Copilot;

/// <summary><see cref="Executed"/> is false when the proposal was decided but nothing ran (rejected, or the payout was no longer Failed).</summary>
public record ProposalDecision(ActionProposal Proposal, bool Executed, string Message);

/// <summary>Human-in-the-loop: the only path from an AI suggestion to a real change.</summary>
public class ProposalService(PayOpsDbContext db, PayoutService payouts)
{
    public Task<List<ActionProposal>> ListAsync(ProposalStatus? status) =>
        db.ActionProposals.AsNoTracking()
            .Where(p => status == null || p.Status == status)
            .OrderByDescending(p => p.CreatedAt).Take(100).ToListAsync();

    public async Task<Result<ProposalDecision>> ApproveAsync(Guid id, string? decidedBy)
    {
        var decided = await Decide(id, ProposalStatus.Approved, decidedBy);
        if (decided.Error is { } error) return error;

        var proposal = decided.Value!;
        var executed = proposal.ActionType switch
        {
            ProposalActions.RetryPayout => await payouts.RequeueAsync(proposal.TargetId),
            _ => throw new InvalidOperationException($"Unknown action {proposal.ActionType}.")
        };
        return new ProposalDecision(proposal, executed,
            executed ? "Payout queued for retry." : "Approved, but the payout is no longer Failed, so nothing was retried.");
    }

    public async Task<Result<ProposalDecision>> RejectAsync(Guid id, string? decidedBy)
    {
        var decided = await Decide(id, ProposalStatus.Rejected, decidedBy);
        if (decided.Error is { } error) return error;
        return new ProposalDecision(decided.Value!, false, "Rejected.");
    }

    private async Task<Result<ActionProposal>> Decide(Guid id, ProposalStatus status, string? decidedBy)
    {
        if (string.IsNullOrWhiteSpace(decidedBy) || decidedBy.Length > 100)
            return new ServiceError(400, "decidedBy is required (max 100 chars).");

        // Conditional update: two people clicking approve at once cannot both win.
        var changed = await db.ActionProposals
            .Where(p => p.Id == id && p.Status == ProposalStatus.PendingApproval)
            .ExecuteUpdateAsync(s => s
                .SetProperty(p => p.Status, status)
                .SetProperty(p => p.DecidedBy, decidedBy)
                .SetProperty(p => p.DecidedAt, DateTime.UtcNow));

        var proposal = await db.ActionProposals.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
        if (proposal is null) return new ServiceError(404, "Proposal not found.");
        if (changed == 0) return new ServiceError(409, $"Proposal was already {proposal.Status}.");
        return proposal;
    }
}
