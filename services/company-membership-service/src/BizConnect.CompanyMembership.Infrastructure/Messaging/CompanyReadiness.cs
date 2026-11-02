using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace BizConnect.CompanyMembership.Infrastructure.Messaging;
public sealed class CompanyReadiness(IServiceScopeFactory scopes, RabbitMqOptions options, RabbitMqConnection connection, BillingInboxConsumer consumer, BizConnect.Tenancy.TenantSchemaSettings storage, BizConnect.Tenancy.TenantSchemaRegistry registry, BizConnect.Tenancy.TenantSchemaProvisioner provisioner) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds is >= 1 and <= 60 ? options.TimeoutSeconds : 5));
            await using var scope = scopes.CreateAsyncScope();
            if (!await scope.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>().Database.CanConnectAsync(timeout.Token))
                return HealthCheckResult.Unhealthy("DATABASE_UNAVAILABLE");
            if (await BizConnect.Tenancy.TenantSchemaHealth.BehindAsync(storage, registry, provisioner, timeout.Token)is { } behind)
                return HealthCheckResult.Unhealthy(behind);
            if (options.Enabled)
            {
                if (!connection.Configured || !consumer.IsConsuming)
                    return HealthCheckResult.Unhealthy("BILLING_CONSUMER_UNAVAILABLE");
                // Fresh RPC on its own channel, not cached IsOpen or the shared consumer channel.
                await using var probe = await connection.OpenChannelAsync(timeout.Token);
                var queue = await probe.QueueDeclarePassiveAsync(options.Queue, timeout.Token);
                if (queue.ConsumerCount == 0)
                    return HealthCheckResult.Unhealthy("BILLING_CONSUMER_UNAVAILABLE");
            }

            return HealthCheckResult.Healthy();
        }
        catch (Exception)
        {
            return HealthCheckResult.Unhealthy("DATABASE_OR_BROKER_UNAVAILABLE");
        }
    }
}
