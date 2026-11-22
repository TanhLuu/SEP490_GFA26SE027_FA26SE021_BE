using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Commands.RestoreArticle;
public sealed class RestoreArticleCommandHandler(IArticleRevisionStore articlePort1, IContentStore articles, ICommunityUnitOfWork unit, ICommunityAccessAuthorizer access, TimeProvider clock, ICurrentActor actor) : IRequestHandler<RestoreArticleCommand, ArticleResponse>
{
    public async Task<ArticleResponse> Handle(RestoreArticleCommand request, CancellationToken ct)
    {
        access.EnsureTenantPermission(request.Tenant, CommunityPermissions.CONTENT_MANAGE);
        var article = await articles.FindArticleAsync(request.Tenant, request.ArticleId, ct) ?? throw new NotFoundException();
        ArticleRules.EnsureVersion(article, request.Version);
        articles.ExpectVersion(article, request.Version);
        articlePort1.AddRevision(ArticleRevisionRules.Capture(article, ContentRules.ConsumerAccount(actor), clock.GetUtcNow()));
        ArticleRules.Restore(article, clock.GetUtcNow());
        await unit.SaveChangesAsync(ct);
        return ArticleResponse.From(article);
    }
}
