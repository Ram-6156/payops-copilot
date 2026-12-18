using System.Text.RegularExpressions;
using PayOps.Domain;

namespace PayOps.Infrastructure.Gateway;

/// <summary>Stands in for Razorpay / Stripe / Cashfree. Outcomes are random but realistic.</summary>
public partial class MockGateway(Random random)
{
    [GeneratedRegex("^[A-Z]{4}0[A-Z0-9]{6}$")]
    private static partial Regex IfscPattern();

    /// <summary>Null means success, otherwise the gateway error code.</summary>
    public string? DecidePaymentOutcome() => random.NextDouble() switch
    {
        < 0.025 => ErrorCodes.CardDeclined,
        < 0.045 => ErrorCodes.InsufficientFunds,
        < 0.055 => ErrorCodes.BadRequest,
        < 0.065 => ErrorCodes.GatewayTimeout,
        _ => null
    };

    public static bool IsValidIfsc(string ifsc) => IfscPattern().IsMatch(ifsc);

    public string? DecidePayoutOutcome(Merchant m) =>
        !IsValidIfsc(m.BeneficiaryIfsc) ? ErrorCodes.InvalidAccount
        : random.NextDouble() < 0.05 ? ErrorCodes.GatewayTimeout
        : null;

    public double Roll() => random.NextDouble();

    public string NewReference(Provider p)
    {
        var prefix = p switch { Provider.Razorpay => "pay_", Provider.Stripe => "pi_", _ => "cf_" };
        Span<byte> bytes = stackalloc byte[8];
        random.NextBytes(bytes);
        return prefix + Convert.ToHexStringLower(bytes);
    }
}
