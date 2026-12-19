using System.ComponentModel;

namespace PayOps.Api.Contracts;

public record AskCopilotRequest(
    [property: Description("Your question in plain English, 3 to 2,000 characters. Example: \"Why are Kirana Mart's payouts failing?\"")]
    string Question);
