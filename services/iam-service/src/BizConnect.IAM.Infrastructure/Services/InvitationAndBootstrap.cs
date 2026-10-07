using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace BizConnect.IAM.Infrastructure.Services;

public sealed class UnconfiguredAccessInvitationMessageSender(ILogger<UnconfiguredAccessInvitationMessageSender> logger) : IAccessInvitationMessageSender
{
    public Task SendInvitationAsync(Guid invitationId, string email, string inviterDisplayName, string roleName, ScopeType type, Guid scopeId,
        string rawToken, DateTimeOffset expiresAt, CancellationToken ct)
    {
        logger.LogWarning("Access invitation delivery is not configured; connect the Notification Service adapter.");
        return Task.CompletedTask;
    }
}
public sealed class SuperAdminBootstrapStartup(IServiceScopeFactory scopes, ILogger<SuperAdminBootstrapStartup> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        // Reuse the canonical seeder to guarantee order even if hosted services start concurrently
        // or AuthorizationSeed is disabled. Never seed a duplicate catalog implementation here.
        var options = scope.ServiceProvider.GetRequiredService<BootstrapSuperAdminOptions>();
        if (options.Enabled)
            await scope.ServiceProvider.GetRequiredService<IAuthorizationSeeder>().SeedAsync(ct);
        BootstrapSuperAdminResult result;
        try { result = await scope.ServiceProvider.GetRequiredService<SuperAdminBootstrapService>().RunAsync(ct); }
        catch (NpgsqlException) when (!options.Enabled)
        {
            // Disabled bootstrap must preserve the API's liveness/readiness failure reporting.
            // Never downgrade a database error when operator provisioning was requested.
            logger.LogWarning("SUPER_ADMIN availability could not be checked while bootstrap is disabled. Check database readiness before configuring first-run provisioning.");
            return;
        }
        if (result == BootstrapSuperAdminResult.Disabled)
            logger.LogWarning("No usable SUPER_ADMIN exists and bootstrap is disabled. Explicitly configure BootstrapSuperAdmin using a secret provider to provision the first administrator.");
        else if (result == BootstrapSuperAdminResult.ExistingAdmin)
            logger.LogInformation("Usable SUPER_ADMIN already exists; bootstrap skipped.");
        else
            logger.LogInformation("SUPER_ADMIN bootstrap completed. Complete mandatory MFA enrollment, change the initial password, and disable/remove bootstrap secrets.");
    }
    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
