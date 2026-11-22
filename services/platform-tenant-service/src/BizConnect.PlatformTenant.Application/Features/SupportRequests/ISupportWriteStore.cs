using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests;
public interface ISupportWriteStore
{
    Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken ct);
    Task<SupportRequest?> LockAsync(Guid? tenant, Guid id, CancellationToken ct);
    void Add(object entity);
    void Remove(SupportAttachment[] attachments);
    Task SaveAsync(CancellationToken ct);
}
