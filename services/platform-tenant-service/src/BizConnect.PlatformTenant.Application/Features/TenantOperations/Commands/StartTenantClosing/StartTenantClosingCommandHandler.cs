using MediatR;
using BizConnect.PlatformTenant.Domain.Rules;

using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.StartTenantClosing;
public sealed class StartTenantClosingCommandHandler(ITenantOperationsReader reader, ITenantOperationsWriter writer, ICurrentAccount currentAccount, TimeProvider timeProvider) : TenantOperationsContext(reader, writer), IRequestHandler<StartTenantClosingCommand, TenantLifecycleResponse>
{
    public async Task<TenantLifecycleResponse> Handle(StartTenantClosingCommand message, CancellationToken cancellationToken)
    {
        Guid tenantId = message.tenantId;
        var actorId = GetAccountId();
        var now = timeProvider.GetUtcNow();
        return await ChangeLifecycleAsync(tenantId, tenant => tenant.StartClosing(actorId, now), now, cancellationToken);
    }

    private Guid GetAccountId() => currentAccount.AccountId ?? throw new ForbiddenException("The authenticated principal has no valid account ID.");
}
