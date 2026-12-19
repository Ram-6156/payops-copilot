using System.ComponentModel;
using PayOps.Domain;

namespace PayOps.Api.Contracts;

public record CreatePaymentRequest(
    [property: Description("Id of the merchant being paid (1 to 20 in the demo data).")] int MerchantId,
    [property: Description("Amount in rupees: more than 0, at most 1,000,000, and at most 2 decimal places.")] decimal Amount,
    [property: Description("Which payment gateway to use: `Razorpay`, `Stripe` or `Cashfree`.")] Provider Provider);
