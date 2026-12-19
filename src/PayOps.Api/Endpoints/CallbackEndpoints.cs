using System.ComponentModel;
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
            .MapPost("/{provider}", Receive).WithName("ReceiveGatewayCallback")
            .WithSummary("Receive a gateway webhook")
            .WithDescription("What a payment gateway calls to report a payment's outcome. The raw JSON body must be signed with " +
                             "HMAC-SHA256 using the webhook secret, sent as a hex string in the `X-Signature` header. " +
                             "Body: `{\"event\":\"payment.captured\" or \"payment.failed\", \"reference\":\"<gateway reference>\", \"errorCode\":null}`. " +
                             "Every call is logged. Result: `Processed` (status updated) or `Duplicate` (already applied, ignored). " +
                             "Errors: `401` bad signature, `400` unreadable body, `404` unknown reference, `413` body over 16 KB.")
            .Accepts<string>("application/json");
        return app;
    }

    // What a real gateway calls. The body is read raw because the signature covers the exact bytes.
    private static async Task<Results<Ok<CallbackResponse>, UnauthorizedHttpResult, BadRequest, NotFound, StatusCodeHttpResult>> Receive(
        [Description("The gateway sending the webhook: `Razorpay`, `Stripe` or `Cashfree`.")] Provider provider, HttpRequest request, CallbackProcessor processor)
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
