using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PayOps.Api.Contracts;
using PayOps.Domain;
using PayOps.Infrastructure;
using PayOps.Infrastructure.Payments;

namespace PayOps.Api.Endpoints;

public static class PayoutEndpoints
{
    public static IEndpointRouteBuilder MapPayoutEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/payouts").WithTags("Payouts");
        group.MapPost("/", Create).WithName("CreatePayout");
        group.MapGet("/{id:guid}", GetById).WithName("GetPayout");
        return app;
    }

    private static async Task<Accepted<Payout>> Create(
        CreatePayoutRequest request, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, PayoutService payouts)
    {
        var payout = await payouts.CreateAsync(request.MerchantId, request.Amount, idempotencyKey!);
        return TypedResults.Accepted($"/api/payouts/{payout.Id}", payout);
    }

    private static async Task<Results<Ok<Payout>, NotFound>> GetById(Guid id, PayOpsDbContext db) =>
        await db.Payouts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id) is { } payout
            ? TypedResults.Ok(payout)
            : TypedResults.NotFound();
}
