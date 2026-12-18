using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PayOps.Infrastructure.Gateway;
using PayOps.Infrastructure.Payments;

namespace PayOps.Infrastructure;

public static class DependencyInjection
{
    public static string PayOpsConnectionString(this IConfiguration configuration) =>
        configuration.GetConnectionString("PayOps") ?? throw new InvalidOperationException("ConnectionStrings:PayOps is missing.");

    /// <summary>Just the database: for read-only hosts such as the MCP server.</summary>
    public static IServiceCollection AddPayOpsDatabase(this IServiceCollection services, IConfiguration configuration) =>
        services.AddDbContext<PayOpsDbContext>(o => o.UseNpgsql(configuration.PayOpsConnectionString()));

    /// <summary>Database, payment services, mock gateway and the Hangfire job server.</summary>
    public static IServiceCollection AddPayOpsInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.PayOpsConnectionString();
        var gatewayOptions = configuration.GetSection("Gateway").Get<GatewayOptions>() ?? new GatewayOptions();
        if (string.IsNullOrWhiteSpace(gatewayOptions.CallbackSecret))
            throw new InvalidOperationException("Gateway:CallbackSecret is missing: webhooks cannot be verified without it.");

        services.AddPayOpsDatabase(configuration);
        services.AddSingleton(gatewayOptions);
        services.AddSingleton(new MockGateway(Random.Shared));
        services.AddScoped<PaymentService>();
        services.AddScoped<PayoutService>();
        services.AddScoped<RefundService>();
        services.AddScoped<CallbackProcessor>();
        services.AddScoped<CallbackSimulator>();

        services.AddHangfire(c => c.UsePostgreSqlStorage(o => o.UseNpgsqlConnection(connectionString)));
        services.AddHangfireServer();
        return services;
    }
}
