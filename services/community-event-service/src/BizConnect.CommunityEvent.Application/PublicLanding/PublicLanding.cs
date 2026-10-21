using MediatR;

namespace BizConnect.CommunityEvent.Application.PublicLanding;

/// <summary>A PUBLIC event that has not ended. RegistrationOpen: members can register now (status OPEN).</summary>
public sealed record PublicEvent(Guid EventId, string Title, string? Description, DateTimeOffset StartsAt, DateTimeOffset EndsAt,
    string? VenueName, string? AddressText, bool Online, bool PaymentRequired, bool RegistrationOpen);
public sealed record PublicArticle(Guid ArticleId, string Title, string? Summary, DateTimeOffset PublishedAt, string? CoverObjectKey = null);
public sealed record PublicLandingContent(Guid TenantId, IReadOnlyList<PublicEvent> Events, IReadOnlyList<PublicArticle> Articles);

/// <summary>Anonymous association portal content: only items the association itself published with PUBLIC visibility.</summary>
public interface IPublicLandingReader { Task<PublicLandingContent> ReadAsync(Guid tenantId, int events, int articles, CancellationToken ct); }

public sealed record GetPublicLandingContentQuery(Guid TenantId, int EventLimit, int ArticleLimit) : IRequest<PublicLandingContent>;

public sealed class GetPublicLandingContentHandler(IPublicLandingReader reader, BizConnect.Caching.IReadCache? cache = null) : IRequestHandler<GetPublicLandingContentQuery, PublicLandingContent>
{
    public const int MaxItems = 12;
    public Task<PublicLandingContent> Handle(GetPublicLandingContentQuery request, CancellationToken ct) =>
        cache is null ? reader.ReadAsync(request.TenantId, Math.Clamp(request.EventLimit, 0, MaxItems), Math.Clamp(request.ArticleLimit, 0, MaxItems), ct)
            : cache.ReadAsync(request.TenantId.ToString("N"), "public-events", new { request.TenantId,
                Events = Math.Clamp(request.EventLimit, 0, MaxItems), Articles = Math.Clamp(request.ArticleLimit, 0, MaxItems) }, 30,
                token => reader.ReadAsync(request.TenantId, Math.Clamp(request.EventLimit, 0, MaxItems), Math.Clamp(request.ArticleLimit, 0, MaxItems), token), ct);
}
