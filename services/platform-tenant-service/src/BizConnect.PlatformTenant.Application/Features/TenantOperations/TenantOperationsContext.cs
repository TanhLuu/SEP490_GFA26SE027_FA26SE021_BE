using LegalVerificationCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Rules;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations;
/// <summary>Shared mechanics of the platform's lifecycle decisions: one tenant row lock, a version check, a reason in the
/// history, and the access and notice messages saved with the change.</summary>
public abstract class TenantOperationsContext(ITenantOperationsReader reader, ITenantOperationsWriter writer, ICurrentAccount currentAccount, TimeProvider timeProvider)
{
    protected readonly ITenantOperationsReader reader = reader;
    protected readonly ITenantOperationsWriter writer = writer;

    protected Guid ActorId => currentAccount.AccountId ?? throw new ForbiddenException("The authenticated principal has no valid account ID.");
    protected DateTimeOffset Now { get; } = timeProvider.GetUtcNow();

    protected Task<TenantLifecycleResponse> ChangeAsync(Guid tenantId, TenantSuspensionRequest request, Func<Tenant, Task> change, CancellationToken ct) =>
        writer.InLockAsync(tenantId, async locked =>
        {
            var tenant = locked ?? throw new NotFoundException("Tenant was not found.");
            RequireVersion(tenant, request);
            try
            {
                await change(tenant);
            }
            catch (DomainValidationException error)
            {
                throw new ConflictException(error.Message, error);
            }

            await writer.SaveAsync(null, ct);
            return new TenantLifecycleResponse(tenant.TenantId, tenant.Status, tenant.ActivatedAt, tenant.ClosedAt, tenant.UpdatedAt, tenant.Version, false);
        }, ct);

    protected static void RequireVersion(Tenant tenant, TenantSuspensionRequest request)
    {
        if (request.Version is null || request.Version != tenant.Version)
            throw new ConflictException("Hiệp hội vừa được cập nhật. Tải lại trước khi thử lại.", "CONCURRENCY_CONFLICT");
    }

    /// <summary>An explicit platform decision supersedes a suspension owned by a legal dossier. This shares the tenant row
    /// lock with dossier decisions, so an approval cannot race it.</summary>
    protected async Task<LegalVerificationCase[]> ReleaseOwnedSuspensionsAsync(Guid tenantId, CancellationToken ct)
    {
        var dossiers = await reader.OwnedSuspensionsAsync(tenantId, ct);
        foreach (var dossier in dossiers)
        {
            dossier.SuspendedByCase = false;
            dossier.UpdatedAt = Now;
            dossier.Version++;
        }

        return dossiers;
    }

    /// <summary>Queues the notice to the administrators and the member companies.</summary>
    protected void StatusNotice(Tenant tenant, string? previousStatus = null) => writer.AddOutbox(OutboxMessageRules.Create(Guid.NewGuid(),
        "platform.tenant.status_changed.v1", "Tenant", tenant.TenantId, 1, JsonSerializer.Serialize(new
        {
            tenantId = tenant.TenantId,
            status = tenant.Status.ToString(),
            reason = tenant.StatusHistory.Last().Reason,
            previousStatus
        }), Now));

    /// <summary>Queues an IAM command for the association's administrator account, ordered by the tenant version.</summary>
    protected async Task AccessAsync(Tenant tenant, string eventType, CancellationToken ct)
    {
        if (await reader.OwnerAsync(tenant.TenantId, ct) is { } owner && owner != Guid.Empty)
            writer.AddOutbox(AssociationAdminAccessRequest.Create(eventType, owner, tenant.TenantId, Now, tenant.Version));
    }
}
