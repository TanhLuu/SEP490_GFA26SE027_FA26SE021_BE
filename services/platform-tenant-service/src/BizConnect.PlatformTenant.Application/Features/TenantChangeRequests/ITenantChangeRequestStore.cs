using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
public interface ITenantChangeRequestStore
{
    /// <summary>One association: newest first. No tenant: every association (platform queue), those waiting for the platform first with the longest wait on top; <paramref name="submittedBefore"/> keeps only those submitted before it.</summary>
    Task<IReadOnlyList<TenantChangeRequest>> ListAsync(Guid? tenantId, TenantChangeRequestStatus? status, CancellationToken ct, DateTimeOffset? submittedBefore = null);
    Task<TenantChangeRequest?> FindAsync(Guid requestId, CancellationToken ct);
    Task<IReadOnlyList<TenantChangeAttachmentInfo>> AttachmentsAsync(TenantChangeRequest request, CancellationToken ct);
    Task<TenantChangeAttachment?> AttachmentAsync(Guid requestId, Guid attachmentId, CancellationToken ct);
    Task<IReadOnlyList<TenantProfileChange>> ProfileChangesAsync(Guid tenantId, CancellationToken ct);
    Task<IReadOnlyDictionary<Guid, string>> TenantNamesAsync(IReadOnlyCollection<Guid> tenantIds, CancellationToken ct);
    Task<T> CurrentAsync<T>(Guid tenantId, Func<Tenant?, T> project, CancellationToken ct);
    /// <summary>One serialized write on the association (its row is locked); saved and committed when the work returns.</summary>
    Task<T> WriteAsync<T>(Guid tenantId, Func<Task> guard, Func<ITenantChangeUnit?, Task<T>> work, CancellationToken ct);
}
