using System.ComponentModel;

namespace PayOps.Api.Contracts;

public record CallbackResponse(
    [property: Description("`Processed`: the payment's status was updated. `Duplicate`: this webhook was already applied, so it was ignored.")]
    string Result);
