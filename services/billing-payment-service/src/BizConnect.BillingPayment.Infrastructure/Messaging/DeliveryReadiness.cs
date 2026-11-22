using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace BizConnect.BillingPayment.Infrastructure.Messaging;
public sealed class DeliveryReadiness(IServiceScopeFactory scopes, IEventTransport transport, IConfiguration config) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<BillingPaymentDbContext>();
            if (!await db.Database.CanConnectAsync(ct))
                return HealthCheckResult.Unhealthy("DATABASE_NOT_READY");
            if ((RabbitMqOptions.Read(config).Enabled || RabbitMqOptions.Read(config).InboxEnabled || bool.TryParse(config["Workers:Outbox:Enabled"], out var enabled) && enabled) && !await transport.ReadyAsync(ct))
                return HealthCheckResult.Unhealthy("BROKER_NOT_READY");
            return HealthCheckResult.Healthy("DATABASE_READY; BROKER_DISABLED_OR_VERIFIED");
        }
        catch (OperationCanceledException)when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return HealthCheckResult.Unhealthy("DEPENDENCY_NOT_READY");
        }
    }
}
