using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests;
public interface ISupportMessageStore
{
    Task<SupportMessagePage> MessagesAsync(Guid id, int page, int size, CancellationToken ct);
    Task<SupportMessage?> ExistingAsync(Guid id, Guid actor, Guid client, CancellationToken ct);
    /// <summary>Author of the newest non-system message, or null when the thread has none.</summary>
    Task<SupportAuthorRole?> LastAuthorAsync(Guid id, CancellationToken ct);
}
