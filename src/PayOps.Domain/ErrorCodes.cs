namespace PayOps.Domain;

/// <summary>Failure codes as the gateways report them, stored as text on payments, payouts and refunds.</summary>
public static class ErrorCodes
{
    public const string GatewayTimeout = "GATEWAY_TIMEOUT";
    public const string BadRequest = "BAD_REQUEST_ERROR";
    public const string CardDeclined = "CARD_DECLINED";
    public const string InsufficientFunds = "INSUFFICIENT_FUNDS";       // customer side
    public const string InvalidAccount = "INVALID_ACCOUNT";             // beneficiary bank details
    public const string InsufficientBalance = "INSUFFICIENT_BALANCE";   // merchant settlement balance

    /// <summary>False for failures a retry cannot fix (bad bank details, low merchant balance): those need the cause fixed first.</summary>
    public static bool IsRetryable(string? code) => code is not (InvalidAccount or InsufficientBalance);

    /// <summary>Plain-English meaning, returned with tool results so the model does not have to guess.</summary>
    public static string Describe(string? code) => code switch
    {
        GatewayTimeout => "The gateway did not answer in time. Gateway-side problem; retryable.",
        BadRequest => "The gateway rejected the request as invalid.",
        CardDeclined => "The customer's bank declined the card. Customer-side; expected in normal traffic.",
        InsufficientFunds => "The customer did not have enough money. Customer-side; expected in normal traffic.",
        InvalidAccount => "The merchant's beneficiary bank details (account number or IFSC) are invalid. Not retryable until the merchant fixes them.",
        InsufficientBalance => "The merchant's settlement balance is too low. Not retryable until the balance is topped up.",
        _ => "Unknown error code."
    };
}
