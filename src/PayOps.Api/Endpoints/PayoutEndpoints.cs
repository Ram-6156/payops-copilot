using System.ComponentModel;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PayOps.Api.Contracts;
using PayOps.Api.ErrorHandling;
using PayOps.Api.Startup;
using PayOps.Domain;
using PayOps.Infrastructure;
using PayOps.Infrastructure.Payments;

namespace PayOps.Api.Endpoints;

public static class PayoutEndpoints
{
    public static IEndpointRouteBuilder MapPayoutEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/payouts").WithTags("Payouts");
        group.MapPost("/", Create).WithName("CreatePayout")
            .WithSummary("Send money to a merchant")
            .WithDescription("Queues a payout and returns it as `Queued` with `202 Accepted`. A background job holds the amount from the " +
                             "merchant's balance, calls the gateway, and gives the money back if the gateway fails. Timeouts are retried " +
                             "up to 3 times. Needs an `Idempotency-Key` header. Errors: `400`, `404` unknown merchant, `409` key reused.");
        group.MapGet("/{id:guid}", GetById).WithName("GetPayout")
            .WithSummary("Get a payout")
            .WithDescription("Returns one payout by id: status, number of attempts and the error code if it failed. `404` if no payout has that id.");
        return app;
    }

    private static async Task<Results<Accepted<Payout>, ProblemHttpResult>> Create(
        CreatePayoutRequest request, [FromHeader(Name = "Idempotency-Key"), Description(OpenApiDocs.IdempotencyKey)] string? idempotencyKey, PayoutService payouts) =>
        (await payouts.CreateAsync(request.MerchantId, request.Amount, idempotencyKey))
            .ToHttp(payout => TypedResults.Accepted($"/api/payouts/{payout.Id}", payout));

    private static async Task<Results<Ok<Payout>, NotFound>> GetById([Description("The payout id returned when it was created.")] Guid id, PayOpsDbContext db) =>
        await db.Payouts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id) is { } payout
            ? TypedResults.Ok(payout)
            : TypedResults.NotFound();
}
