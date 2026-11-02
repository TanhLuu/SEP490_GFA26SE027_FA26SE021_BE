using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.ReadArticle;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticleRevision;
public sealed class GetArticleRevisionQueryHandler(ISender sender, IArticleRevisionStore articlePort1) : IRequestHandler<GetArticleRevisionQuery, ArticleRevisionView>
{
    public async Task<ArticleRevisionView> Handle(GetArticleRevisionQuery request, CancellationToken ct)
    {
        await sender.Send(new ReadArticleQuery(request.Tenant, request.ArticleId, true, false), ct);
        return await articlePort1.RevisionAsync(request.ArticleId, request.RevisionId, ct) ?? throw new NotFoundException();
    }
}
