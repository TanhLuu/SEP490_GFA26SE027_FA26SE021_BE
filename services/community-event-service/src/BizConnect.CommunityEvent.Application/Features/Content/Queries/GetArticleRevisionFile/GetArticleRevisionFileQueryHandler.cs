using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.ReadArticle;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticleRevisionFile;
/// <summary>
/// Lets managers see the images and files an older revision used, including ones a later edit removed. Same access as
/// reading the revision; only a file that revision lists is served. Such files are kept while any revision lists them.
/// </summary>
public sealed class GetArticleRevisionFileQueryHandler(ISender sender, IArticleRevisionStore revisions, IArticleFileStore articleFiles) : IRequestHandler<GetArticleRevisionFileQuery, ArticleFileDownload>
{
    public async Task<ArticleFileDownload> Handle(GetArticleRevisionFileQuery request, CancellationToken ct)
    {
        await sender.Send(new ReadArticleQuery(request.Tenant, request.ArticleId, true, false), ct);
        var revision = await revisions.RevisionAsync(request.ArticleId, request.RevisionId, ct) ?? throw new NotFoundException();
        var key = request.FileId.ToString("D");
        if (!revision.Content.Media.Any(x => x.MediaType is ArticleMediaType.IMAGE or ArticleMediaType.FILE && string.Equals(x.ObjectKey, key, StringComparison.OrdinalIgnoreCase)))
            throw new NotFoundException();
        return await articleFiles.FileAsync(request.Tenant, request.FileId, ct) ?? throw new NotFoundException();
    }
}
