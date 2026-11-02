using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Commands.DeleteArticle;
public sealed class DeleteArticleCommandHandler(IContentStore articles, ICommunityUnitOfWork unit, ICommunityAccessAuthorizer access) : IRequestHandler<DeleteArticleCommand>
{
    public async Task Handle(DeleteArticleCommand request, CancellationToken ct)
    {
        access.EnsureTenantPermission(request.Tenant, CommunityPermissions.CONTENT_MANAGE);
        var article = await articles.FindArticleAsync(request.Tenant, request.ArticleId, ct) ?? throw new NotFoundException();
        ArticleRules.EnsureVersion(article, request.Version);
        if (article.Status != ArticleStatus.DRAFT)
            throw new ContentStateException();
        articles.ExpectVersion(article, request.Version);
        articles.Delete(article);
        await unit.SaveChangesAsync(ct);
    }
}
