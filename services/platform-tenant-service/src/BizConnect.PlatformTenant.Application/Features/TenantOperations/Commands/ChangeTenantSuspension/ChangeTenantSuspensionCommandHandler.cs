using MediatR;
using BizConnect.PlatformTenant.Domain.Rules;

using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.ChangeTenantSuspension;
public sealed class ChangeTenantSuspensionCommandHandler(ITenantOperationsReader reader, ITenantOperationsWriter writer, ICurrentAccount currentAccount, TimeProvider timeProvider) : TenantOperationsContext(reader, writer), IRequestHandler<ChangeTenantSuspensionCommand, TenantLifecycleResponse>
{
    public async Task<TenantLifecycleResponse> Handle(ChangeTenantSuspensionCommand message, CancellationToken ct)
    {
        Guid tenantId = message.tenantId;
        bool suspend = message.suspend;
        TenantSuspensionRequest request = message.request;
        var actorId = GetAccountId();
        var now = timeProvider.GetUtcNow();
        return await writer.InLockAsync(tenantId, async locked =>
        {
            var tenant = locked ?? throw new NotFoundException("Tenant was not found.");
            if (request.Version is null || request.Version != tenant.Version)
                throw new ConflictException("Tenant was updated. Reload before trying again.");
            try
            {
                if (suspend)
                    tenant.Suspend(actorId, request.Reason, now);
                else
                    tenant.Restore(actorId, request.Reason, now);
            }
            catch (DomainValidationException error)
            {
                throw new ConflictException(error.Message, error);
            }

            // An explicit platform decision supersedes automatic legal-case suspension ownership.
            // This shares the tenant row lock with dossier decisions, so approval cannot race a manual suspension.
            var dossiers = await reader.OwnedSuspensionsAsync(tenantId, ct);
            foreach (var dossier in dossiers)
            {
                dossier.SuspendedByCase = false;
                dossier.UpdatedAt = now;
                dossier.Version++;
            }

            // A restoration gives an overdue request a fresh deadline; otherwise the next enforcement pass would suspend
            // the association again at once.
            if (!suspend)
                foreach (var open in await reader.OpenRequestsAsync(tenantId, ct))
                {
                    if (open.DueAt is not { } due || due > now)
                        continue;
                    open.DueAt = now.AddDays(BizConnect.PlatformTenant.Application.Features.AssociationVerification.AssociationVerificationRules.DefaultDueDays);
                    open.UpdatedAt = now;
                    if (!dossiers.Contains(open))
                        open.Version++;
                }

            // A temporary suspension preserves IAM grants; only the separate closing flow may revoke them.
            var history = tenant.StatusHistory.Last();
            writer.AddOutbox(OutboxMessageRules.Create(Guid.NewGuid(), "platform.tenant.status_changed.v1", "Tenant", tenantId, 1, JsonSerializer.Serialize(new { tenantId, status = tenant.Status.ToString(), reason = history.Reason }), now));
            await writer.SaveAsync(null, ct);
            return MapLifecycle(tenant, false);
        }, ct);
    }

    private Guid GetAccountId() => currentAccount.AccountId ?? throw new ForbiddenException("The authenticated principal has no valid account ID.");
}
