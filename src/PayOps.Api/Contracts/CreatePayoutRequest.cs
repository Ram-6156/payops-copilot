using System.ComponentModel;

namespace PayOps.Api.Contracts;

public record CreatePayoutRequest(
    [property: Description("Id of the merchant to pay out to (1 to 20 in the demo data).")] int MerchantId,
    [property: Description("Amount in rupees taken from the merchant's balance: more than 0, at most 1,000,000, at most 2 decimals.")] decimal Amount);
