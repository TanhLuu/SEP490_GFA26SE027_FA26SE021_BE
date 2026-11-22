using BizConnect.CommunityEvent.Application.Features.PublicLanding;
using MediatR;
using BizConnect.CommunityEvent.Application.Common;

namespace BizConnect.CommunityEvent.Application.Features.PublicLanding.Queries.GetPublicLandingContent;
public sealed class GetPublicLandingContentQueryHandler(IPublicLandingStore reader, BizConnect.Caching.IReadCache? cache = null) : IRequestHandler<GetPublicLandingContentQuery, PublicLandingContent>
{
    public const int MaxItems = 12;
    public Task<PublicLandingContent> Handle(GetPublicLandingContentQuery request, CancellationToken ct) => cache is null ? reader.ReadAsync(request.TenantId, Math.Clamp(request.EventLimit, 0, MaxItems), Math.Clamp(request.ArticleLimit, 0, MaxItems), ct) : cache.ReadAsync(request.TenantId.ToString("N"), "public-events", new { request.TenantId, Events = Math.Clamp(request.EventLimit, 0, MaxItems), Articles = Math.Clamp(request.ArticleLimit, 0, MaxItems) }, 30, token => reader.ReadAsync(request.TenantId, Math.Clamp(request.EventLimit, 0, MaxItems), Math.Clamp(request.ArticleLimit, 0, MaxItems), token), ct);
}
