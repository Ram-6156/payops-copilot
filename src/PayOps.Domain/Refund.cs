using System.ComponentModel;

namespace PayOps.Domain;

public class Refund
{
    public Guid Id { get; set; }
    public Guid TransactionId { get; set; }
    public Transaction? Transaction { get; set; }
    public decimal Amount { get; set; }
    public RefundStatus Status { get; set; }
    [Description("`INSUFFICIENT_BALANCE` when the merchant's balance could not cover the refund. Empty unless `Failed`.")]
    public string? ErrorCode { get; set; }
    public required string IdempotencyKey { get; set; }
    public DateTime CreatedAt { get; set; }
}
