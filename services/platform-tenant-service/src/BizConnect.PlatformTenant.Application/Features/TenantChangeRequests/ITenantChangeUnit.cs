using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
/// <summary>The association and its requests inside one locked write.</summary>
public interface ITenantChangeUnit
{
    Tenant Tenant { get; }

    TenantProfile Profile { get; }

    Task<TenantChangeRequest?> RequestAsync(Guid requestId);
    Task<bool> HasOpenRequestAsync();
    /// <summary>Attachments currently part of the request (removed ones excluded).</summary>
    Task<int> AttachmentCountAsync(Guid requestId);
    /// <summary>Whether another association already holds this (normalized) tax ID.</summary>
    Task<bool> TaxIdTakenAsync(string taxId);
    Task<TenantChangeAttachment?> AttachmentAsync(Guid requestId, Guid attachmentId);
    void Add(object entity);
    void Remove(object entity);
}
