using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.SaveWorkspaceDescription;
public sealed class SaveWorkspaceDescriptionCommandHandler(ITenantWorkspaceStore store, ITenantOperationalGate gate, TimeProvider clock) : IRequestHandler<SaveWorkspaceDescriptionCommand, TenantProfile>
{
    public Task<TenantProfile> Handle(SaveWorkspaceDescriptionCommand r, CancellationToken cancellationToken)
    {
        var tenantId = r.TenantId;
        var description = r.Description;
        var actorId = r.Actor;
        var updatedAt = r.Now;
        var expectedUpdatedAt = r.Expected;
        return store.InLockAsync<TenantProfile>(tenantId, async () =>
        {
            await gate.EnsureAsync(tenantId, clock.GetUtcNow(), cancellationToken);
            var tenant = WorkspacePersistenceRules.Required(await store.ReadAsync(tenantId, true, cancellationToken), tenantId, true);
            var profile = tenant.Profile ?? throw new NotFoundException($"TenantProfile for Tenant '{tenantId}' was not found.");
            if (expectedUpdatedAt is null || profile.UpdatedAt != expectedUpdatedAt.Value.ToUniversalTime())
                throw new ConflictException("Tenant profile changed; reload before saving.");
            // Identity and contact values change only through a platform-approved change request.
            var before = profile.Description;
            profile.UpdateDescription(description, updatedAt);
            Record(tenantId, "DESCRIPTION", before, profile.Description, actorId, updatedAt);
            await store.SaveAsync(cancellationToken);
            return profile;
        }, cancellationToken);
    }

    private void Record(Guid tenantId, string field, string? oldValue, string? newValue, Guid actorId, DateTimeOffset at)
    {
        if (oldValue == newValue)
            return;
        if (WorkspacePersistenceRules.Change(tenantId, field, oldValue, newValue, actorId, at)is { } change)
            store.Add(change);
    }
}
