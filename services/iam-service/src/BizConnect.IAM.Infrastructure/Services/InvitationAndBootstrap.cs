using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.IAM.Infrastructure.Services;

public sealed class UnconfiguredAccessInvitationMessageSender(ILogger<UnconfiguredAccessInvitationMessageSender> logger) : IAccessInvitationMessageSender
{
    public Task SendInvitationAsync(string email, string inviterDisplayName, string roleName, ScopeType type, Guid scopeId,
        string rawToken, DateTimeOffset expiresAt, CancellationToken ct)
    {
        logger.LogWarning("Access invitation delivery is not configured; connect the Notification Service adapter.");
        return Task.CompletedTask;
    }
}
public sealed class SuperAdminBootstrapStartup(IServiceScopeFactory scopes) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        await scope.ServiceProvider.GetRequiredService<SuperAdminBootstrapService>().RunAsync(ct);
    }
    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
