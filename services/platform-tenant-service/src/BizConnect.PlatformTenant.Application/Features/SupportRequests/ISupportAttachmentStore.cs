using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests;
public interface ISupportAttachmentStore
{
    Task<SupportAttachment[]> PendingAsync(Guid id, Guid actor, Guid[] ids, CancellationToken ct);
    Task<int> PendingCountAsync(Guid id, Guid actor, CancellationToken ct);
    Task<SupportAttachment?> FindAsync(Guid id, Guid attachment, Guid actor, CancellationToken ct);
    Task<SupportAttachment[]> LockExpiredAsync(DateTimeOffset cutoff, CancellationToken ct);
}
