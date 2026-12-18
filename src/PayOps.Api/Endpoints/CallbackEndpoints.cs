using Microsoft.AspNetCore.Http.HttpResults;
using PayOps.Api.Contracts;
using PayOps.Domain;
using PayOps.Infrastructure.Payments;

namespace PayOps.Api.Endpoints;

public static class CallbackEndpoints
{
    private const int MaxPayloadBytes = 16_384;

    public static IEndpointRouteBuilder MapCallbackEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGroup("/api/callbacks").WithTags("Webhooks")
            .MapPost("/{provider}", Receive).WithName("ReceiveGatewayCallback");
        return app;
    }

    // What a real gateway calls. The body is read raw because the signature covers the exact bytes.
    private static async Task<Results<Ok<CallbackResponse>, UnauthorizedHttpResult, BadRequest, NotFound, StatusCodeHttpResult>> Receive(
        Provider provider, HttpRequest request, CallbackProcessor processor)
    {
        if (request.ContentLength is null or > MaxPayloadBytes) return TypedResults.StatusCode(StatusCodes.Status413PayloadTooLarge);

        using var reader = new StreamReader(request.Body);
        var payload = await reader.ReadToEndAsync();

        return await processor.HandleAsync(provider, payload, request.Headers["X-Signature"]) switch
        {
            CallbackResult.InvalidSignature => TypedResults.Unauthorized(),
            CallbackResult.BadPayload => TypedResults.BadRequest(),
            CallbackResult.UnknownReference => TypedResults.NotFound(),
            var result => TypedResults.Ok(new CallbackResponse(result.ToString()))
        };
    }
}
