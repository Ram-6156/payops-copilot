using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using OllamaSharp;
using PayOps.Copilot.Rag;
using PayOps.Copilot.Tools;
using PayOps.Infrastructure;

namespace PayOps.Copilot;

public static class DependencyInjection
{
    /// <summary>Model clients, runbook search and the read-only tools. Needs AddPayOpsDatabase.</summary>
    public static IServiceCollection AddPayOpsCopilotTools(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection("Copilot").Get<CopilotOptions>() ?? new CopilotOptions();
        services.AddSingleton(options);

        // Ollama locally. Any IChatClient works here (OpenAI, Azure OpenAI, Anthropic): swap these two registrations.
        services.AddSingleton<IChatClient>(_ => new OllamaApiClient(OllamaHttp(options), options.ChatModel));
        services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(_ => new OllamaApiClient(OllamaHttp(options), options.EmbeddingModel));

        services.AddSingleton(_ =>
        {
            var builder = new NpgsqlDataSourceBuilder(configuration.PayOpsConnectionString());
            builder.UseVector();
            return builder.Build();
        });
        services.AddSingleton<RunbookStore>();
        services.AddScoped<OpsTools>();
        services.AddScoped<RunbookTools>();
        return services;
    }

    /// <summary>Everything the API needs: tools plus the agent, approvals and triage. Needs AddPayOpsInfrastructure.</summary>
    public static IServiceCollection AddPayOpsCopilot(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddPayOpsCopilotTools(configuration);
        services.AddScoped<ActionTools>();
        services.AddScoped<CopilotService>();
        services.AddScoped<ProposalService>();
        services.AddScoped<TriageService>();
        return services;
    }

    private static HttpClient OllamaHttp(CopilotOptions o) =>
        new() { BaseAddress = new Uri(o.OllamaUrl), Timeout = TimeSpan.FromSeconds(o.TimeoutSeconds) };
}
