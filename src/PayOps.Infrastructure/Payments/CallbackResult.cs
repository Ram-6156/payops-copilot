namespace PayOps.Infrastructure.Payments;

public enum CallbackResult { Processed, Duplicate, InvalidSignature, BadPayload, UnknownReference }
