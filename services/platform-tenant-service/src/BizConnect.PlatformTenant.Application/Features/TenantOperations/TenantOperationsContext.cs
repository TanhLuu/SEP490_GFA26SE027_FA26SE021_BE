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

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations;
public abstract class TenantOperationsContext(ITenantOperationsReader reader, ITenantOperationsWriter writer)
{
    protected readonly ITenantOperationsReader reader = reader;
    protected readonly ITenantOperationsWriter writer = writer;
    protected static TenantLifecycleResponse MapLifecycle(Tenant tenant, bool already) => new(tenant.TenantId, tenant.Status, tenant.ActivatedAt, tenant.ClosedAt, tenant.UpdatedAt, tenant.Version, already);
    protected async Task<TenantLifecycleResponse> ChangeLifecycleAsync(Guid tenantId, Func<Tenant, bool> transition, DateTimeOffset now, CancellationToken ct)
    {
        try
        {
            return await writer.InLockAsync(tenantId, async locked =>
            {
                var tenant = locked ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
                var changed = transition(tenant);
                if (changed)
                {
                    var owner = await reader.OwnerAsync(tenantId, ct);
                    if (owner.HasValue && owner.Value != Guid.Empty)
                        writer.AddOutbox(AssociationAdminAccessRequest.Create(tenant.Status == TenantStatus.ACTIVE ? IntegrationEventTypes.AssociationAdminAccessActivationRequested : IntegrationEventTypes.AssociationAdminAccessRevocationRequested, owner.Value, tenantId, now, tenant.Version));
                }

                await writer.SaveAsync(null, ct);
                return MapLifecycle(tenant, !changed);
            }, ct);
        }
        catch (DomainValidationException exception)
        {
            throw new ConflictException(exception.Message, exception);
        }
    }
}
