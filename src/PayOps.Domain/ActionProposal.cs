namespace PayOps.Domain;

/// <summary>An action the AI suggested. Nothing runs until a person approves it.</summary>
public class ActionProposal
{
    public Guid Id { get; set; }
    public required string ActionType { get; set; }
    public Guid TargetId { get; set; }
    public required string Reason { get; set; }
    public ProposalStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? DecidedBy { get; set; }
}
