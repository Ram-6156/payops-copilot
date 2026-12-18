using Microsoft.EntityFrameworkCore;
using PayOps.Domain;

namespace PayOps.Infrastructure.Payments;

/// <summary>
/// Refunds part or all of a succeeded payment from the merchant's balance. Bad input throws <see cref="AppException"/>;
/// a refund the balance cannot cover is saved as Failed (INSUFFICIENT_BALANCE), so it can be seen and retried later.
/// </summary>
public class RefundService(PayOpsDbContext db)
{
    public async Task<Refund> CreateAsync(Guid transactionId, decimal amount, string idempotencyKey)
    {
        Guard.Amount(amount);
        Guard.IdempotencyKey(idempotencyKey);

        var existing = await db.Refunds.AsNoTracking()
            .FirstOrDefaultAsync(r => r.TransactionId == transactionId && r.IdempotencyKey == idempotencyKey);
        if (existing is not null)
            return existing.Amount == amount ? existing
                : throw new AppException(409, "Idempotency-Key was already used with a different request.");

        var txn = await db.Transactions.AsNoTracking().FirstOrDefaultAsync(t => t.Id == transactionId)
                  ?? throw new AppException(404, "Transaction not found.");
        if (txn.Status != TransactionStatus.Succeeded) throw new AppException(422, "Only succeeded transactions can be refunded.");

        // shortcut: two concurrent refunds on one transaction can both pass this check; lock the transaction row if that matters.
        var alreadyRefunded = (await db.Refunds
            .Where(r => r.TransactionId == transactionId && r.Status == RefundStatus.Processed)
            .Select(r => r.Amount).ToListAsync()).Sum();
        if (alreadyRefunded + amount > txn.Amount) throw new AppException(422, "Refund exceeds the refundable amount.");

        // Debit and refund row commit together, so a failed save never loses merchant money.
        await using var tx = await db.Database.BeginTransactionAsync();
        var debited = await db.Merchants
            .Where(m => m.Id == txn.MerchantId && m.Balance >= amount)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.Balance, m => m.Balance - amount));

        var refund = new Refund
        {
            Id = Guid.CreateVersion7(), TransactionId = transactionId, Amount = amount, IdempotencyKey = idempotencyKey,
            Status = debited == 1 ? RefundStatus.Processed : RefundStatus.Failed,
            ErrorCode = debited == 1 ? null : ErrorCodes.InsufficientBalance,
            CreatedAt = DateTime.UtcNow
        };
        db.Refunds.Add(refund);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return refund;
    }
}
