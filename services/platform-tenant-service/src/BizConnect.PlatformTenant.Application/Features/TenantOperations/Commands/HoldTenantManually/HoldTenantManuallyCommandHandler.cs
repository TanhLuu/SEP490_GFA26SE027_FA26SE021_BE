using MediatR;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.HoldTenantManually;
public sealed class HoldTenantManuallyCommandHandler(ITenantOperationsReader reader, ITenantOperationsWriter writer, ICurrentAccount currentAccount, TimeProvider timeProvider) : TenantOperationsContext(reader, writer, currentAccount, timeProvider), IRequestHandler<HoldTenantManuallyCommand, TenantLifecycleResponse>
{
    public Task<TenantLifecycleResponse> Handle(HoldTenantManuallyCommand message, CancellationToken ct) => ChangeAsync(message.TenantId, message.Request, async tenant =>
    {
        tenant.HoldManually(ActorId, message.Request.Reason, Now);
        if ((await ReleaseOwnedSuspensionsAsync(message.TenantId, ct)).Length == 0)
            throw new ConflictException("Hiệp hội đã được đình chỉ thủ công.", "SUSPENSION_ALREADY_MANUAL");
        StatusNotice(tenant, tenant.Status.ToString());
    }, ct);
}
