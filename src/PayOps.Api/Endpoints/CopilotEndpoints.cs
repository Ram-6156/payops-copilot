using Microsoft.AspNetCore.Http.HttpResults;
using PayOps.Api.Contracts;
using PayOps.Copilot;
using PayOps.Domain;

namespace PayOps.Api.Endpoints;

public static class CopilotEndpoints
{
    public static IEndpointRouteBuilder MapCopilotEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/copilot").WithTags("Copilot");
        group.MapPost("/ask", Ask).WithName("AskCopilot");

        group.MapGet("/proposals", ListProposals).WithName("ListProposals");
        group.MapPost("/proposals/{id:guid}/approve", Approve).WithName("ApproveProposal");
        group.MapPost("/proposals/{id:guid}/reject", Reject).WithName("RejectProposal");

        group.MapPost("/triage", RunTriage).WithName("RunTriage");
        group.MapGet("/triage", RecentTriage).WithName("ListTriageReports");
        return app;
    }

    private static async Task<Ok<CopilotAnswer>> Ask(AskCopilotRequest request, CopilotService copilot, CancellationToken ct) =>
        TypedResults.Ok(await copilot.AskAsync(request.Question, ct));

    private static async Task<Ok<List<ActionProposal>>> ListProposals(ProposalService proposals, ProposalStatus? status) =>
        TypedResults.Ok(await proposals.ListAsync(status));

    private static async Task<Ok<ProposalDecision>> Approve(Guid id, ProposalDecisionRequest request, ProposalService proposals) =>
        TypedResults.Ok(await proposals.ApproveAsync(id, request.DecidedBy));

    private static async Task<Ok<ProposalDecision>> Reject(Guid id, ProposalDecisionRequest request, ProposalService proposals) =>
        TypedResults.Ok(await proposals.RejectAsync(id, request.DecidedBy));

    /// <summary>Runs triage now. The hourly job uses 1 hour; pass more to look at older (e.g. seeded) incidents.</summary>
    private static async Task<Ok<TriageReport>> RunTriage(TriageService triage, CancellationToken ct, int hoursBack = 1) =>
        TypedResults.Ok(await triage.RunAsync(Math.Clamp(hoursBack, 1, 720), ct));

    private static async Task<Ok<List<TriageReport>>> RecentTriage(TriageService triage, int take = 20) =>
        TypedResults.Ok(await triage.RecentAsync(take));
}
