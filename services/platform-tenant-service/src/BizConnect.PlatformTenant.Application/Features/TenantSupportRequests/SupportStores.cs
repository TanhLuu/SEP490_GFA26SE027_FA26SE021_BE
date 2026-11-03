using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSupportRequests;
public interface ISupportMessageStore
{
    Task<SupportMessagePage> MessagesAsync(Guid id, int page, int size, CancellationToken ct);
    Task<SupportMessage?> ExistingAsync(Guid id, Guid actor, Guid client, CancellationToken ct);
}

public interface ISupportAttachmentStore
{
    Task<SupportAttachment[]> PendingAsync(Guid id, Guid actor, Guid[] ids, CancellationToken ct);
    Task<int> PendingCountAsync(Guid id, Guid actor, CancellationToken ct);
    Task<SupportAttachment?> FindAsync(Guid id, Guid attachment, Guid actor, CancellationToken ct);
    Task<SupportAttachment[]> LockExpiredAsync(DateTimeOffset cutoff, CancellationToken ct);
}

public interface ISupportWriteStore
{
    Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken ct);
    Task<SupportRequest?> LockAsync(Guid? tenant, Guid id, CancellationToken ct);
    void Add(object entity);
    void Remove(SupportAttachment[] attachments);
    Task SaveAsync(CancellationToken ct);
}
