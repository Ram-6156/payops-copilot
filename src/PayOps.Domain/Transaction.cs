using System.ComponentModel;

namespace PayOps.Domain;

/// <summary>A pay-in: a customer paying a merchant through a gateway.</summary>
public class Transaction
{
    public Guid Id { get; set; }
    public int MerchantId { get; set; }
    public Merchant? Merchant { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "INR";
    public Provider Provider { get; set; }
    public TransactionStatus Status { get; set; }
    [Description("Why the payment failed, for example `GATEWAY_TIMEOUT` or `BAD_REQUEST_ERROR`. Empty unless `Failed`.")]
    public string? ErrorCode { get; set; }
    [Description("The gateway's own id for this payment. Webhooks refer to the payment by this value.")]
    public required string GatewayReference { get; set; }
    public required string IdempotencyKey { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
