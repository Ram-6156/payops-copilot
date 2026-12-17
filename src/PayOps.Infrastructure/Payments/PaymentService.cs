using Hangfire;
using Microsoft.EntityFrameworkCore;
using PayOps.Domain;
using PayOps.Infrastructure.Gateway;

namespace PayOps.Infrastructure.Payments;

/// <summary>A request the caller got wrong; the API maps StatusCode to the HTTP response.</summary>
public class AppException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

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

internal static class Guard
{
    public static void Amount(decimal amount)
    {
        if (amount <= 0 || amount > 1_000_000) throw new AppException(400, "Amount must be between 0 and 1,000,000.");
        if (decimal.Round(amount, 2) != amount) throw new AppException(400, "Amount can have at most 2 decimal places.");
    }

    public static void IdempotencyKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > 64) throw new AppException(400, "Idempotency-Key header is required (max 64 chars).");
    }
}
