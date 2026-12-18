namespace PayOps.Domain;

/// <summary>Every webhook received, valid or not: the audit trail incidents are debugged from.</summary>
public class CallbackLog
{
    public long Id { get; set; }
    public Provider Provider { get; set; }
    public required string EventType { get; set; }
    public required string ReferenceId { get; set; }
    public required string Payload { get; set; }
    public bool SignatureValid { get; set; }
    public bool IsDuplicate { get; set; }
    public DateTime ReceivedAt { get; set; }
}
