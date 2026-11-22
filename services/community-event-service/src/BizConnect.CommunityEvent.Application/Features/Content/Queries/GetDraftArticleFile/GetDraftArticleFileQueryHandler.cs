using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Queries.GetDraftArticleFile;
public sealed class GetDraftArticleFileQueryHandler(IArticleFileStore articleFiles, ICommunityAccessAuthorizer access, ICurrentActor actor) : IRequestHandler<GetDraftArticleFileQuery, ArticleFileDownload>
{
    public async Task<ArticleFileDownload> Handle(GetDraftArticleFileQuery request, CancellationToken ct)
    {
        access.EnsureTenantPermission(request.Tenant, CommunityPermissions.CONTENT_MANAGE);
        if (!await articleFiles.OwnFileAsync(request.Tenant, request.FileId, ContentRules.ConsumerAccount(actor), ct))
            throw new NotFoundException();
        return await articleFiles.FileAsync(request.Tenant, request.FileId, ct) ?? throw new NotFoundException();
    }
}
