using PayOps.Domain;

namespace PayOps.Api.Contracts;

/// <summary>Filters for GET /api/payments, bound from the query string. Described in the endpoint's description:
/// shortcut: [Description] on [AsParameters] members crashes OpenAPI generation in .NET 10.0.16; move it back here once fixed.</summary>
public record PaymentQuery(
    TransactionStatus? Status,
    Provider? Provider,
    int? MerchantId,
    DateTime? From,
    DateTime? To,
    int Take = 50);