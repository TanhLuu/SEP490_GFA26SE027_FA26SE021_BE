using MediatR;
using BizConnect.PlatformTenant.Domain.Rules;

using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.ReactivateTenant;
public sealed class ReactivateTenantCommandHandler(ITenantOperationsReader reader, ITenantOperationsWriter writer, ICurrentAccount currentAccount, TimeProvider timeProvider) : TenantOperationsContext(reader, writer), IRequestHandler<ReactivateTenantCommand, TenantLifecycleResponse>
{
    public async Task<TenantLifecycleResponse> Handle(ReactivateTenantCommand message, CancellationToken cancellationToken)
    {
        Guid tenantId = message.tenantId;
        var actorId = GetAccountId();
        var now = timeProvider.GetUtcNow();
        return await ChangeLifecycleAsync(tenantId, tenant => tenant.Reactivate(actorId, now), now, cancellationToken);
    }

    private Guid GetAccountId() => currentAccount.AccountId ?? throw new ForbiddenException("The authenticated principal has no valid account ID.");
}
