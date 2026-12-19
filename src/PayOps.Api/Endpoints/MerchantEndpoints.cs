using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using PayOps.Domain;
using PayOps.Infrastructure;

namespace PayOps.Api.Endpoints;

public static class MerchantEndpoints
{
    public static IEndpointRouteBuilder MapMerchantEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGroup("/api/merchants").WithTags("Merchants")
            .MapGet("/", List).WithName("ListMerchants")
            .WithSummary("List all merchants")
            .WithDescription("Returns the 20 demo merchants with their id, balance and bank details. Use these ids in the other requests. " +
                             "Kirana Mart has an invalid IFSC on purpose, so its payouts fail.");
        return app;
    }

    private static async Task<Ok<List<Merchant>>> List(PayOpsDbContext db) =>
        TypedResults.Ok(await db.Merchants.AsNoTracking().OrderBy(m => m.Id).ToListAsync());
}
