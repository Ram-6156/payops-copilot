namespace PayOps.Domain;

public class Refund
{
    public Guid Id { get; set; }
    public Guid TransactionId { get; set; }
    public Transaction? Transaction { get; set; }
    public decimal Amount { get; set; }
    public RefundStatus Status { get; set; }
    public string? ErrorCode { get; set; }
    public required string IdempotencyKey { get; set; }
    public DateTime CreatedAt { get; set; }
}
