using MediatR;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.ChangeTenantSuspension;
public sealed class ChangeTenantSuspensionCommandHandler(ITenantOperationsReader reader, ITenantOperationsWriter writer, ICurrentAccount currentAccount, TimeProvider timeProvider, ITenantLifecycleFacts facts) : TenantOperationsContext(reader, writer, currentAccount, timeProvider), IRequestHandler<ChangeTenantSuspensionCommand, TenantLifecycleResponse>
{
    public async Task<TenantLifecycleResponse> Handle(ChangeTenantSuspensionCommand message, CancellationToken ct)
    {
        var (tenantId, suspend, request) = message;
        // An association must not return to work with nobody able to manage it.
        if (!suspend)
        {
            if (await reader.OwnerAsync(tenantId, ct) is not { } owner || owner == Guid.Empty)
                throw new ConflictException("Hiệp hội không có tài khoản quản trị viên nên không thể khôi phục.", "ADMIN_ACCOUNT_MISSING");
            if (!(await facts.AdministratorAsync(tenantId, owner, ct)).Granted)
                throw new ConflictException("Quản trị viên hiệp hội chưa nhận được quyền quản trị. Bấm Gửi lại quyền và chờ quyền có hiệu lực rồi khôi phục.", "ADMIN_ACCESS_NOT_GRANTED");
        }

        return await ChangeAsync(tenantId, request, async tenant =>
        {
            if (suspend)
                tenant.Suspend(ActorId, request.Reason, Now);
            else
                tenant.Restore(ActorId, request.Reason, Now);
            var dossiers = await ReleaseOwnedSuspensionsAsync(tenantId, ct);

            // A restoration gives an overdue request a fresh deadline; otherwise the next enforcement pass would suspend
            // the association again at once.
            if (!suspend)
                foreach (var open in await reader.OpenRequestsAsync(tenantId, ct))
                {
                    if (open.Severity != AssociationVerificationSeverity.SUSPEND || open.DueAt is not { } due || due > Now)
                        continue;
                    open.DueAt = Now.AddDays(AssociationVerificationRules.DefaultDueDays);
                    open.UpdatedAt = Now;
                    if (!dossiers.Contains(open))
                        open.Version++;
                }

            // A suspension preserves IAM grants; only closing revokes them.
            StatusNotice(tenant);
        }, ct);
    }
}
