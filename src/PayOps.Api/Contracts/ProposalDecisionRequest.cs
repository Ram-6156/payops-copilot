namespace PayOps.Api.Contracts;

/// <summary>Who approved or rejected a proposal. shortcut: taken from the body until the API has authentication.</summary>
public record ProposalDecisionRequest(string DecidedBy);
