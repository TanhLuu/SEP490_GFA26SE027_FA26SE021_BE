using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests;
public interface ISupportMessageStore
{
    Task<SupportMessagePage> MessagesAsync(Guid id, int page, int size, CancellationToken ct);
    Task<SupportMessage?> ExistingAsync(Guid id, Guid actor, Guid client, CancellationToken ct);
}
