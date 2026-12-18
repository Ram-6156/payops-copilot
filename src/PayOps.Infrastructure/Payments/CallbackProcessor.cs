using Microsoft.EntityFrameworkCore;
using PayOps.Domain;
using PayOps.Infrastructure.Gateway;

namespace PayOps.Infrastructure.Payments;

/// <summary>
/// Handles a gateway webhook: verifies its HMAC signature, logs it (even when rejected), and moves the payment out of
/// Pending at most once, so duplicate or concurrent deliveries are harmless.
/// </summary>
public class CallbackProcessor(PayOpsDbContext db, GatewayOptions options)
{
    public async Task<CallbackResult> HandleAsync(Provider provider, string payload, string? signature)
    {
        var valid = CallbackSigner.Verify(options.CallbackSecret, payload, signature);
        var parsed = valid ? CallbackPayload.Parse(payload) : null;
        var eventType = parsed?.Event ?? "unknown";
        var reference = parsed?.Reference ?? "unknown";

        var seenBefore = parsed is not null && await db.CallbackLogs.AnyAsync(c =>
            c.ReferenceId == reference && c.EventType == eventType && c.SignatureValid && !c.IsDuplicate);

        // Log everything, even rejected calls: this table is what incidents get debugged from.
        db.CallbackLogs.Add(new CallbackLog
        {
            Provider = provider, EventType = eventType, ReferenceId = reference, Payload = payload,
            SignatureValid = valid, IsDuplicate = seenBefore, ReceivedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        if (!valid) return CallbackResult.InvalidSignature;
        if (parsed is null || parsed.Event is not (CallbackPayload.Captured or CallbackPayload.Failed)) return CallbackResult.BadPayload;
        if (seenBefore) return CallbackResult.Duplicate;

        var status = parsed.Event == CallbackPayload.Captured ? TransactionStatus.Succeeded : TransactionStatus.Failed;
        var errorCode = status == TransactionStatus.Failed ? parsed.ErrorCode ?? ErrorCodes.BadRequest : null;

        // Conditional update: only a Pending transaction moves, so concurrent duplicates cannot both apply.
        var updated = await db.Transactions
            .Where(t => t.GatewayReference == reference && t.Provider == provider && t.Status == TransactionStatus.Pending)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.Status, status)
                .SetProperty(t => t.ErrorCode, errorCode)
                .SetProperty(t => t.UpdatedAt, DateTime.UtcNow));
        if (updated == 1) return CallbackResult.Processed;

        return await db.Transactions.AnyAsync(t => t.GatewayReference == reference && t.Provider == provider)
            ? CallbackResult.Duplicate
            : CallbackResult.UnknownReference;
    }
}
