using MediatR;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.ResendAdministratorAccess;
public sealed class ResendAdministratorAccessCommandHandler(ITenantOperationsReader reader, ITenantOperationsWriter writer, ICurrentAccount currentAccount, TimeProvider timeProvider, ITenantLifecycleFacts facts) : TenantOperationsContext(reader, writer, currentAccount, timeProvider), IRequestHandler<ResendAdministratorAccessCommand, TenantLifecycleResponse>
{
    public async Task<TenantLifecycleResponse> Handle(ResendAdministratorAccessCommand message, CancellationToken ct)
    {
        if (await reader.OwnerAsync(message.TenantId, ct) is not { } owner || owner == Guid.Empty)
            throw new ConflictException("Hiệp hội không có tài khoản quản trị viên để gửi quyền.", "ADMIN_ACCOUNT_MISSING");
        var state = await facts.AdministratorAsync(message.TenantId, owner, ct);
        if (state.Granted)
            throw new ConflictException("Quản trị viên hiệp hội đã có quyền quản trị.", "ADMIN_ACCESS_ALREADY_GRANTED");
        if (!state.CanSignIn)
            throw new ConflictException("Tài khoản quản trị viên hiệp hội đang bị khóa hoặc chưa xác minh email. Mở khóa hoặc bàn giao tài khoản trước.", "ADMIN_ACCOUNT_NOT_ELIGIBLE");
        return await ChangeAsync(message.TenantId, message.Request, async tenant =>
        {
            tenant.RecordAccessResend(ActorId, message.Request.Reason, Now);
            await AccessAsync(tenant, IntegrationEventTypes.AssociationAdminAccessActivationRequested, ct);
        }, ct);
    }
}
