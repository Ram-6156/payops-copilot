using Microsoft.EntityFrameworkCore;
using PayOps.Domain;
using PayOps.Infrastructure.Gateway;

namespace PayOps.Infrastructure.Payments;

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
