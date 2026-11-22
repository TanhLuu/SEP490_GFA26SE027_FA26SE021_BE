using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.ReadArticle;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Queries.GetPublicArticle;
public sealed class GetPublicArticleQueryHandler(ISender sender) : IRequestHandler<GetPublicArticleQuery, ArticleResponse>
{
    public async Task<ArticleResponse> Handle(GetPublicArticleQuery request, CancellationToken ct) => ArticleResponse.From(await sender.Send(new ReadArticleQuery(request.Tenant, request.ArticleId, false, true), ct));
}
