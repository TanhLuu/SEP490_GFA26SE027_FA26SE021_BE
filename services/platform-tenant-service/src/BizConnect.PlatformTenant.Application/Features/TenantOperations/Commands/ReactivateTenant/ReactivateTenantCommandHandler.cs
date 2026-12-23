using MediatR;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.ReactivateTenant;
public sealed class ReactivateTenantCommandHandler(ITenantOperationsReader reader, ITenantOperationsWriter writer, ICurrentAccount currentAccount, TimeProvider timeProvider, ITenantLifecycleFacts facts) : TenantOperationsContext(reader, writer, currentAccount, timeProvider), IRequestHandler<ReactivateTenantCommand, TenantLifecycleResponse>
{
    public async Task<TenantLifecycleResponse> Handle(ReactivateTenantCommand message, CancellationToken ct)
    {
        if (await reader.OwnerAsync(message.TenantId, ct) is not { } owner || owner == Guid.Empty)
            throw new ConflictException("Hiệp hội không có tài khoản quản trị viên nên không thể mở lại.", "ADMIN_ACCOUNT_MISSING");
        if (!(await facts.AdministratorAsync(message.TenantId, owner, ct)).CanSignIn)
            throw new ConflictException("Tài khoản quản trị viên hiệp hội đang bị khóa hoặc chưa xác minh email. Mở khóa hoặc bàn giao tài khoản trước khi mở lại hiệp hội.", "ADMIN_ACCOUNT_NOT_ELIGIBLE");
        return await ChangeAsync(message.TenantId, message.Request, async tenant =>
        {
            var previous = tenant.Status.ToString();
            tenant.Reopen(ActorId, message.Request.Reason, Now);
            await AccessAsync(tenant, IntegrationEventTypes.AssociationAdminAccessActivationRequested, ct);
            StatusNotice(tenant, previous);
        }, ct);
    }
}
