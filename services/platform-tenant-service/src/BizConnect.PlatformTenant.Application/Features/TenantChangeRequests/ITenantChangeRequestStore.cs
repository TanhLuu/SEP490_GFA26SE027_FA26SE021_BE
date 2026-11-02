using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
public interface ITenantChangeRequestStore
{
    /// <summary>Newest first. No tenant: every association (platform queue).</summary>
    Task<IReadOnlyList<TenantChangeRequest>> ListAsync(Guid? tenantId, TenantChangeRequestStatus? status, CancellationToken ct);
    Task<TenantChangeRequest?> FindAsync(Guid requestId, CancellationToken ct);
    Task<IReadOnlyList<TenantChangeAttachmentInfo>> AttachmentsAsync(TenantChangeRequest request, CancellationToken ct);
    Task<TenantChangeAttachment?> AttachmentAsync(Guid requestId, Guid attachmentId, CancellationToken ct);
    Task<IReadOnlyList<TenantProfileChange>> ProfileChangesAsync(Guid tenantId, CancellationToken ct);
    Task<IReadOnlyDictionary<Guid, string>> TenantNamesAsync(IReadOnlyCollection<Guid> tenantIds, CancellationToken ct);
    Task<T> CurrentAsync<T>(Guid tenantId, Func<Tenant?, T> project, CancellationToken ct);
    /// <summary>One serialized write on the association (its row is locked); saved and committed when the work returns.</summary>
    Task<T> WriteAsync<T>(Guid tenantId, Func<Task> guard, Func<ITenantChangeUnit?, Task<T>> work, CancellationToken ct);
}

/// <summary>The association and its requests inside one locked write.</summary>
public interface ITenantChangeUnit
{
    Tenant Tenant { get; }

    TenantProfile Profile { get; }

    Task<TenantChangeRequest?> RequestAsync(Guid requestId);
    Task<bool> HasOpenRequestAsync();
    Task<int> AttachmentCountAsync(Guid requestId);
    Task<TenantChangeAttachment?> AttachmentAsync(Guid requestId, Guid attachmentId);
    void Add(object entity);
    void Remove(object entity);
}
