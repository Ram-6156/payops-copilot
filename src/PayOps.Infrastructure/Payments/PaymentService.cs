using Hangfire;
using Microsoft.EntityFrameworkCore;
using PayOps.Domain;
using PayOps.Infrastructure.Gateway;

namespace PayOps.Infrastructure.Payments;

/// <summary>
/// Creates pay-ins. Idempotent per merchant and Idempotency-Key: a repeat returns the original, a different body gets 409.
/// The payment starts Pending; its result arrives later by webhook (see <see cref="CallbackProcessor"/>).
/// </summary>
public class PaymentService(PayOpsDbContext db, MockGateway gateway, IBackgroundJobClient jobs)
{
    public async Task<Transaction> CreateAsync(int merchantId, decimal amount, Provider provider, string idempotencyKey)
    {
        Guard.Amount(amount);
        Guard.IdempotencyKey(idempotencyKey);
        if (!await db.Merchants.AnyAsync(m => m.Id == merchantId)) throw new AppException(404, "Merchant not found.");

        var existing = await Find(merchantId, idempotencyKey);
        if (existing is not null) return SameRequestOrConflict(existing, amount, provider);

        var now = DateTime.UtcNow;
        var txn = new Transaction
        {
            Id = Guid.CreateVersion7(), MerchantId = merchantId, Amount = amount, Provider = provider,
            Status = TransactionStatus.Pending, GatewayReference = gateway.NewReference(provider),
            IdempotencyKey = idempotencyKey, CreatedAt = now, UpdatedAt = now
        };
        db.Transactions.Add(txn);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException)
        {
            // Lost a race with a concurrent request using the same key.
            db.ChangeTracker.Clear();
            var winner = await Find(merchantId, idempotencyKey);
            if (winner is null) throw;
            return SameRequestOrConflict(winner, amount, provider);
        }

        // The mock gateway answers asynchronously, like a real one: by webhook a few seconds later.
        jobs.Schedule<CallbackSimulator>(s => s.DeliverAsync(txn.Id), TimeSpan.FromSeconds(2 + gateway.Roll() * 13));
        return txn;
    }

    private Task<Transaction?> Find(int merchantId, string key) =>
        db.Transactions.AsNoTracking().FirstOrDefaultAsync(t => t.MerchantId == merchantId && t.IdempotencyKey == key);

    private static Transaction SameRequestOrConflict(Transaction t, decimal amount, Provider provider) =>
        t.Amount == amount && t.Provider == provider ? t
        : throw new AppException(409, "Idempotency-Key was already used with a different request.");
}
