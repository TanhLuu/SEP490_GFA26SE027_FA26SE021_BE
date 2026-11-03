using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using BizConnect.PlatformTenant.Application.Features.TenantUsage;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.TenantOperationsStartClosing;
public sealed class TenantOperationsStartClosingCommandHandler(ITenantOperationsReader reader, ITenantOperationsWriter writer, ICurrentAccount currentAccount, TimeProvider timeProvider) : TenantOperationsContext(reader, writer), IRequestHandler<TenantOperationsStartClosingCommand, TenantLifecycleResponse>
{
    public async Task<TenantLifecycleResponse> Handle(TenantOperationsStartClosingCommand message, CancellationToken token)
    {
        Guid tenantId = message.tenantId;
        CancellationToken cancellationToken = token;
        var actorId = GetAccountId();
        var now = timeProvider.GetUtcNow();
        return await ChangeLifecycleAsync(tenantId, tenant => tenant.StartClosing(actorId, now), now, token);
    }

    private Guid GetAccountId() => currentAccount.AccountId ?? throw new ForbiddenException("The authenticated principal has no valid account ID.");
}
