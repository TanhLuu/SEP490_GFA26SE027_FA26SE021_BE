using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
public static class WorkspacePersistenceRules
{
    public static Tenant Required(Tenant? tenant, Guid id, bool active = false)
    {
        if (tenant is null)
            throw new NotFoundException($"Tenant '{id}' was not found.");
        if (active && tenant.Status != TenantStatus.ACTIVE)
            throw new ConflictException($"Tenant must be ACTIVE for workspace operations; current status is {tenant.Status}.");
        return tenant;
    }

    public static TenantProfileChange? Change(Guid tenantId, string field, string? oldValue, string? newValue, Guid actorId, DateTimeOffset at) => oldValue == newValue ? null : new TenantProfileChange
    {
        ChangeId = Guid.NewGuid(),
        TenantId = tenantId,
        Field = field,
        OldValue = oldValue,
        NewValue = newValue,
        Source = TenantProfileChangeSource.TENANT_EDIT,
        ChangedByAccountId = actorId,
        ChangedAt = at
    };
}
