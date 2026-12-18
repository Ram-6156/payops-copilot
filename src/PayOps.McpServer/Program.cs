using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;
using PayOps.Copilot;
using PayOps.Copilot.Tools;
using PayOps.Infrastructure;

// MCP server over stdio: lets Claude Desktop, Claude Code, Cursor or VS Code call the same read-only
// investigation tools the copilot uses. Proposing actions is deliberately not exposed here.
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory // MCP clients start us from any folder; read appsettings.json next to the exe
});

// stdout carries the MCP protocol, so all logs must go to stderr.
builder.Logging.ClearProviders();
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

builder.Services.AddPayOpsDatabase(builder.Configuration);
builder.Services.AddPayOpsCopilotTools(builder.Configuration);

var tools = new[] { typeof(OpsTools), typeof(RunbookTools) }.SelectMany(type =>
    ToolCatalog.ToolMethods(type).Select(method =>
        McpServerTool.Create(method, ctx => ctx.Services!.GetRequiredService(type))));

builder.Services.AddMcpServer().WithStdioServerTransport().WithTools(tools);

await builder.Build().RunAsync();
