using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace PayOps.Api.Startup;

/// <summary>The introduction and section descriptions shown at the top of the API reference (/scalar).</summary>
public static class OpenApiDocs
{
    public const string IdempotencyKey =
        "Any unique text up to 64 characters. Resending the same key and body returns the original instead of creating a duplicate.";

    private const string Introduction = """
        An AI assistant for payment operations, on top of a small payment backend with a **mock gateway**
        (Razorpay, Stripe and Cashfree behave like the real ones, but no real money moves). All data is synthetic.

        ### How the pieces fit
        1. **Payments, payouts and refunds** are created here. A payment starts as `Pending`; the gateway
           confirms it a few seconds later by calling the **webhook** endpoint, which moves it to `Succeeded` or `Failed`.
        2. **Payouts** run in a background job (Hangfire): the money is held first, then sent; timeouts are retried up to 3 times.
        3. The **copilot** answers questions about this data. It reads it through read-only tools, uses the runbooks
           (incident playbooks) for the fix, and can only **propose** an action such as a payout retry.
           A person approves or rejects each proposal; nothing changes until then.
        4. **Triage** runs every hour, finds problems with plain code, and asks the model only to summarise them.

        ### Before you try a request
        - **Idempotency-Key header:** every *create* request needs one (any unique text, up to 64 characters).
          Sending the same key and body again returns the original result instead of creating a duplicate;
          the same key with a different body is refused with `409`.
        - **Errors** come back as [ProblemDetails](https://www.rfc-editor.org/rfc/rfc9457) JSON: `status`, `title`
          and a `detail` that says what was wrong.
        - **Try it out:** merchant ids 1 to 20 exist in the demo data (`GET /api/merchants`). Copilot answers come
          from a local model and can take up to a minute.
        - **Local use only:** there is no login. Do not expose this API to a network.
        """;

    private static readonly (string Name, string Description)[] Sections =
    [
        ("Merchants", "The 20 demo shops whose money moves through the system, with their balance and bank details."),
        ("Payments", "Money coming **in** from a customer. Created as `Pending`; the gateway's webhook later marks it `Succeeded` or `Failed`."),
        ("Payouts", "Money going **out** to a merchant's bank account. Processed in the background with retries for timeouts."),
        ("Refunds", "Money returned to a customer from a succeeded payment, taken from the merchant's balance."),
        ("Webhooks", "What a payment gateway calls to report a payment's outcome. Every call must be signed; duplicates are ignored."),
        ("Copilot", "The AI layer: ask questions, review its proposed actions, and read or run triage reports."),
    ];

    /// <summary>Adds the OpenAPI document with the introduction and a description for every section.</summary>
    public static IServiceCollection AddPayOpsOpenApi(this IServiceCollection services) =>
        services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info = new OpenApiInfo { Title = "Payment Operations Copilot API", Version = "v1", Description = Introduction };
            document.Tags = new HashSet<OpenApiTag>(Sections.Select(s => new OpenApiTag { Name = s.Name, Description = s.Description }));
            // No absolute server URL: "Try it" then calls the page's own origin, so it also works through the UI's dev proxy without CORS.
            document.Servers?.Clear();
            return Task.CompletedTask;
        }));
}
