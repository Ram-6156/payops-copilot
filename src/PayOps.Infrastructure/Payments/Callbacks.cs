using Microsoft.EntityFrameworkCore;
using PayOps.Domain;
using PayOps.Infrastructure.Gateway;

namespace PayOps.Infrastructure.Payments;

public enum CallbackResult { Processed, Duplicate, InvalidSignature, BadPayload, UnknownReference }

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

/// <summary>Plays the gateway's side: sends the signed webhook, sometimes twice, sometimes never.</summary>
public class CallbackSimulator(PayOpsDbContext db, MockGateway gateway, GatewayOptions options, CallbackProcessor processor)
{
    public async Task DeliverAsync(Guid transactionId)
    {
        var txn = await db.Transactions.AsNoTracking().FirstOrDefaultAsync(t => t.Id == transactionId);
        if (txn is null || txn.Status != TransactionStatus.Pending) return;
        if (gateway.Roll() < options.DroppedCallbackRate) return;

        var error = gateway.DecidePaymentOutcome();
        var payload = new CallbackPayload(error is null ? CallbackPayload.Captured : CallbackPayload.Failed, txn.GatewayReference, error).ToJson();
        var signature = CallbackSigner.Sign(options.CallbackSecret, payload);

        // shortcut: calls the processor in-process instead of POSTing to /api/callbacks; use HttpClient if the gateway moves out of process.
        await processor.HandleAsync(txn.Provider, payload, signature);
        if (gateway.Roll() < options.DuplicateCallbackRate) await processor.HandleAsync(txn.Provider, payload, signature);
    }
}
