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

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.TenantOperationsChangeSuspension;
public sealed class TenantOperationsChangeSuspensionCommandHandler(ITenantOperationsReader reader, ITenantOperationsWriter writer, ICurrentAccount currentAccount, TimeProvider timeProvider) : TenantOperationsContext(reader, writer), IRequestHandler<TenantOperationsChangeSuspensionCommand, TenantLifecycleResponse>
{
    public async Task<TenantLifecycleResponse> Handle(TenantOperationsChangeSuspensionCommand message, CancellationToken token)
    {
        Guid tenantId = message.tenantId;
        bool suspend = message.suspend;
        TenantSuspensionRequest request = message.request;
        CancellationToken ct = token;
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

            // A temporary suspension preserves IAM grants; only the separate closing flow may revoke them.
            var history = tenant.StatusHistory.Last();
            writer.AddOutbox(OutboxMessage.Create(Guid.NewGuid(), "platform.tenant.status_changed.v1", "Tenant", tenantId, 1, System.Text.Json.JsonSerializer.Serialize(new { tenantId, status = tenant.Status.ToString(), reason = history.Reason }), now));
            await writer.SaveAsync(null, ct);
            return MapLifecycle(tenant, false);
        }, ct);
    }

    private Guid GetAccountId() => currentAccount.AccountId ?? throw new ForbiddenException("The authenticated principal has no valid account ID.");
}
