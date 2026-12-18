namespace PayOps.Api.Contracts;

public record CreateRefundRequest(Guid TransactionId, decimal Amount);
