using System.ComponentModel;

namespace PayOps.Api.Contracts;

/// <summary>Who approved or rejected a proposal. shortcut: taken from the body until the API has authentication.</summary>
public record ProposalDecisionRequest(
    [property: Description("Name of the person deciding, up to 100 characters. Saved with the decision for the audit trail.")]
    string DecidedBy);
