using System.ComponentModel;
using Microsoft.AspNetCore.Http.HttpResults;
using PayOps.Api.Contracts;
using PayOps.Api.ErrorHandling;
using PayOps.Copilot;
using PayOps.Domain;

namespace PayOps.Api.Endpoints;

public static class CopilotEndpoints
{
    public static IEndpointRouteBuilder MapCopilotEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/copilot").WithTags("Copilot");
        group.MapPost("/ask", Ask).WithName("AskCopilot")
            .WithSummary("Ask the copilot a question")
            .WithDescription("Ask in plain English, for example *\"Why are Kirana Mart's payouts failing?\"*. The model looks at the data " +
                             "through read-only tools, uses the matching runbooks, and answers with root cause, evidence and recommended action. " +
                             "The response also lists every tool it called, the runbooks it used, any actions it proposed, and the tokens and time it took. " +
                             "Runs on a local model, so it can take up to a minute. `400` if the question is under 3 or over 2,000 characters.");

        group.MapGet("/proposals", ListProposals).WithName("ListProposals")
            .WithSummary("List proposed actions")
            .WithDescription("Actions the copilot suggested, newest first (up to 100). Filter by `status`, usually `PendingApproval` " +
                             "to see what is waiting for a person.");
        group.MapPost("/proposals/{id:guid}/approve", Approve).WithName("ApproveProposal")
            .WithSummary("Approve a proposed action")
            .WithDescription("Approves the proposal and runs it once, for example re-queues a failed payout. `executed` is `false` if the " +
                             "target changed meanwhile (the payout is no longer `Failed`). Errors: `400` missing `decidedBy`, " +
                             "`404` unknown proposal, `409` already approved or rejected.");
        group.MapPost("/proposals/{id:guid}/reject", Reject).WithName("RejectProposal")
            .WithSummary("Reject a proposed action")
            .WithDescription("Rejects the proposal; nothing runs. Errors: `400` missing `decidedBy`, `404` unknown proposal, " +
                             "`409` already decided.");

        group.MapPost("/triage", RunTriage).WithName("RunTriage")
            .WithSummary("Run triage now")
            .WithDescription("Scans the chosen time window for problems (failure spikes, stuck payments, failing payouts and refunds), " +
                             "asks the model for a short summary, saves the report and returns it. The same job runs every hour " +
                             "over the last hour. Use `hoursBack=96` to see the seeded demo incidents.");
        group.MapGet("/triage", RecentTriage).WithName("ListTriageReports")
            .WithSummary("List triage reports")
            .WithDescription("The most recent triage reports, newest first.");
        return app;
    }

    private static async Task<Results<Ok<CopilotAnswer>, ProblemHttpResult>> Ask(
        AskCopilotRequest request, CopilotService copilot, CancellationToken ct) =>
        (await copilot.AskAsync(request.Question, ct)).ToHttp(TypedResults.Ok);

    private static async Task<Ok<List<ActionProposal>>> ListProposals(ProposalService proposals,
        [Description("Only proposals in this status: `PendingApproval`, `Approved` or `Rejected`. Leave empty for all.")] ProposalStatus? status) =>
        TypedResults.Ok(await proposals.ListAsync(status));

    private static async Task<Results<Ok<ProposalDecision>, ProblemHttpResult>> Approve(
        [Description("The proposal id, from the copilot's answer or the proposals list.")] Guid id, ProposalDecisionRequest request, ProposalService proposals) =>
        (await proposals.ApproveAsync(id, request.DecidedBy)).ToHttp(TypedResults.Ok);

    private static async Task<Results<Ok<ProposalDecision>, ProblemHttpResult>> Reject(
        [Description("The proposal id, from the copilot's answer or the proposals list.")] Guid id, ProposalDecisionRequest request, ProposalService proposals) =>
        (await proposals.RejectAsync(id, request.DecidedBy)).ToHttp(TypedResults.Ok);

    private static async Task<Ok<TriageReport>> RunTriage(TriageService triage, CancellationToken ct,
        [Description("How many hours back to scan, 1 to 720. Default 1 (what the hourly job uses); 96 covers the seeded incidents.")] int hoursBack = 1) =>
        TypedResults.Ok(await triage.RunAsync(Math.Clamp(hoursBack, 1, 720), ct));

    private static async Task<Ok<List<TriageReport>>> RecentTriage(TriageService triage, [Description("How many reports to return. Default 20.")] int take = 20) =>
        TypedResults.Ok(await triage.RecentAsync(take));
}
