using MediatR;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.CloseTenant;
public sealed class CloseTenantCommandHandler(ITenantOperationsReader reader, ITenantOperationsWriter writer, ICurrentAccount currentAccount, TimeProvider timeProvider, TenantClosingCheck closing) : TenantOperationsContext(reader, writer, currentAccount, timeProvider), IRequestHandler<CloseTenantCommand, TenantLifecycleResponse>
{
    public async Task<TenantLifecycleResponse> Handle(CloseTenantCommand message, CancellationToken ct)
    {
        var tenant = await reader.TenantAsync(message.TenantId, ct) ?? throw new NotFoundException("Tenant was not found.");
        RequireVersion(tenant, message.Request);
        tenant.RequireSuspendedForClosing();
        // Other services are asked before the lock. The association is already suspended, so the only obligation it can
        // still create is a package purchase, which the check inside the lock sees.
        await closing.RequireClearAsync(tenant, ct);
        return await ChangeAsync(message.TenantId, message.Request, async locked =>
        {
            await closing.RequirePlatformClearAsync(locked, ct);
            locked.Close(ActorId, message.Request.Reason, Now);
            await ReleaseOwnedSuspensionsAsync(message.TenantId, ct);
            await AccessAsync(locked, IntegrationEventTypes.AssociationAdminAccessRevocationRequested, ct);
            StatusNotice(locked);
        }, ct);
    }
}
