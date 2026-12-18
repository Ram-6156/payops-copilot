using System.Text.Json.Serialization;
using Hangfire;
using PayOps.Api.Endpoints;
using PayOps.Api.ErrorHandling;
using PayOps.Api.Startup;
using PayOps.Copilot;
using PayOps.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddPayOpsInfrastructure(builder.Configuration);
builder.Services.AddPayOpsCopilot(builder.Configuration);
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddExceptionHandler<AppExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

var app = builder.Build();

if (await app.MigrateAndRunCommandsAsync(args)) return;

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseHangfireDashboard("/hangfire"); // local requests only by default
}

app.ScheduleRecurringJobs();

app.MapMerchantEndpoints();
app.MapPaymentEndpoints();
app.MapPayoutEndpoints();
app.MapRefundEndpoints();
app.MapCallbackEndpoints();
app.MapCopilotEndpoints();

app.Run();
