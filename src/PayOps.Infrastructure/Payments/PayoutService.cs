using Hangfire;
using Microsoft.EntityFrameworkCore;
using PayOps.Domain;
using PayOps.Infrastructure.Gateway;

namespace PayOps.Infrastructure.Payments;

/// <summary>
/// Sends money to merchants' bank accounts through Hangfire jobs. The balance is reserved before the gateway call and
/// returned if it fails. Every job is safe to run twice. GATEWAY_TIMEOUT is retried up to <see cref="MaxAttempts"/> times.
/// </summary>
public class PayoutService(PayOpsDbContext db, MockGateway gateway, IBackgroundJobClient jobs)
{
    public const int MaxAttempts = 3;

    public async Task<Payout> CreateAsync(int merchantId, decimal amount, string idempotencyKey)
    {
        Guard.Amount(amount);
        Guard.IdempotencyKey(idempotencyKey);
        if (!await db.Merchants.AnyAsync(m => m.Id == merchantId)) throw new AppException(404, "Merchant not found.");

        var existing = await Find(merchantId, idempotencyKey);
        if (existing is not null) return SameRequestOrConflict(existing, amount);

        var now = DateTime.UtcNow;
        var payout = new Payout
        {
            Id = Guid.CreateVersion7(), MerchantId = merchantId, Amount = amount, Status = PayoutStatus.Queued,
            IdempotencyKey = idempotencyKey, CreatedAt = now, UpdatedAt = now
        };
        db.Payouts.Add(payout);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            var winner = await Find(merchantId, idempotencyKey);
            if (winner is null) throw;
            return SameRequestOrConflict(winner, amount);
        }

        jobs.Enqueue<PayoutService>(s => s.ProcessAsync(payout.Id));
        return payout;
    }

    /// <summary>Hangfire job. Safe to run twice: only the run that claims the Queued payout does anything.</summary>
    public async Task ProcessAsync(Guid payoutId)
    {
        var claimed = await db.Payouts
            .Where(p => p.Id == payoutId && p.Status == PayoutStatus.Queued)
            .ExecuteUpdateAsync(s => s
                .SetProperty(p => p.Status, PayoutStatus.Processing)
                .SetProperty(p => p.Attempts, p => p.Attempts + 1)
                .SetProperty(p => p.UpdatedAt, DateTime.UtcNow));
        if (claimed == 0) return;

        var payout = await db.Payouts.AsNoTracking().SingleAsync(p => p.Id == payoutId);
        var merchant = await db.Merchants.AsNoTracking().SingleAsync(m => m.Id == payout.MerchantId);

        // Reserve the money first; the conditional update means the balance can never go negative.
        var reserved = await db.Merchants
            .Where(m => m.Id == merchant.Id && m.Balance >= payout.Amount)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.Balance, m => m.Balance - payout.Amount));
        if (reserved == 0)
        {
            await Finish(payoutId, PayoutStatus.Failed, ErrorCodes.InsufficientBalance);
            return;
        }

        var error = gateway.DecidePayoutOutcome(merchant);
        if (error is null)
        {
            await Finish(payoutId, PayoutStatus.Processed, null);
            return;
        }

        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Merchants.Where(m => m.Id == merchant.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.Balance, m => m.Balance + payout.Amount));
        await Finish(payoutId, PayoutStatus.Failed, error);
        await tx.CommitAsync();
    }

    /// <summary>Recurring Hangfire job: requeues payouts that failed for a retryable reason.</summary>
    public async Task RetryFailedAsync()
    {
        var ids = await db.Payouts
            .Where(p => p.Status == PayoutStatus.Failed && p.ErrorCode == ErrorCodes.GatewayTimeout && p.Attempts < MaxAttempts)
            .Select(p => p.Id).Take(500).ToListAsync();

        foreach (var id in ids) await RequeueAsync(id);
    }

    /// <summary>Moves a Failed payout back to Queued and schedules it. False if it was not Failed.</summary>
    public async Task<bool> RequeueAsync(Guid payoutId)
    {
        var requeued = await db.Payouts
            .Where(p => p.Id == payoutId && p.Status == PayoutStatus.Failed)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PayoutStatus.Queued).SetProperty(p => p.ErrorCode, (string?)null));
        if (requeued == 1) jobs.Enqueue<PayoutService>(s => s.ProcessAsync(payoutId));
        return requeued == 1;
    }

    private Task<int> Finish(Guid id, PayoutStatus status, string? error) =>
        db.Payouts.Where(p => p.Id == id).ExecuteUpdateAsync(s => s
            .SetProperty(p => p.Status, status)
            .SetProperty(p => p.ErrorCode, error)
            .SetProperty(p => p.UpdatedAt, DateTime.UtcNow));

    private Task<Payout?> Find(int merchantId, string key) =>
        db.Payouts.AsNoTracking().FirstOrDefaultAsync(p => p.MerchantId == merchantId && p.IdempotencyKey == key);

    private static Payout SameRequestOrConflict(Payout p, decimal amount) =>
        p.Amount == amount ? p : throw new AppException(409, "Idempotency-Key was already used with a different request.");
}
