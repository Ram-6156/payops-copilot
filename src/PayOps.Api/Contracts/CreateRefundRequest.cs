using System.ComponentModel;

namespace PayOps.Api.Contracts;

public record CreateRefundRequest(
    [property: Description("Id of the `Succeeded` payment to refund.")] Guid TransactionId,
    [property: Description("Amount in rupees to refund. All refunds together cannot exceed the payment amount.")] decimal Amount);
