using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.ReadArticle;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Queries.DownloadArticleFile;
/// <summary>Serves only a file the readable article actually attaches.</summary>
public sealed class DownloadArticleFileQueryHandler(ISender sender, IArticleFileStore articleFiles) : IRequestHandler<DownloadArticleFileQuery, ArticleFileDownload>
{
    public async Task<ArticleFileDownload> Handle(DownloadArticleFileQuery request, CancellationToken ct)
    {
        var article = await sender.Send(new ReadArticleQuery(request.Tenant, request.ArticleId, request.Management, request.Anonymous), ct);
        if (!article.Media.Any(x => x.ObjectKey == request.FileId.ToString("D") && x.MediaType is ArticleMediaType.IMAGE or ArticleMediaType.FILE))
            throw new NotFoundException();
        return await articleFiles.FileAsync(request.Tenant, request.FileId, ct) ?? throw new NotFoundException();
    }
}
