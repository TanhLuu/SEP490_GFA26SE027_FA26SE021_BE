using MediatR;
using BizConnect.CommunityEvent.Application.Common;

namespace BizConnect.CommunityEvent.Application.Features.PublicLanding;
/// <summary>A PUBLIC event that has not ended. RegistrationOpen: members can register now (status OPEN).</summary>
public sealed record PublicEvent(Guid EventId, string Title, string? Description, DateTimeOffset StartsAt, DateTimeOffset EndsAt, string? VenueName, string? AddressText, bool Online, bool PaymentRequired, bool RegistrationOpen);
public sealed record PublicArticle(Guid ArticleId, string Title, string? Summary, DateTimeOffset PublishedAt, string? CoverObjectKey = null);
public sealed record PublicLandingContent(Guid TenantId, IReadOnlyList<PublicEvent> Events, IReadOnlyList<PublicArticle> Articles);
/// <summary>Anonymous association portal content: only items the association itself published with PUBLIC visibility.</summary>
public interface IPublicLandingStore
{
    Task<PublicLandingContent> ReadAsync(Guid tenantId, int events, int articles, CancellationToken ct);
    Task<PageResult<PublicArticle>> ArticlesAsync(Guid tenantId, int page, int pageSize, CancellationToken ct);
}
