using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.DeleteArticle;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.RecordArticleRead;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.RestoreArticle;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.UploadArticleFile;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.DownloadArticleFile;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticleRevision;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticleRevisionFile;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticleRevisions;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticleStatistics;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetDraftArticleFile;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetPublicArticle;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CommunityEvent.API.Controllers;
[ApiController, Route("api/tenants/{tenantId:guid}/articles")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ArticleWorkspaceController(ISender sender) : ControllerBase
{
    [HttpPost("uploads"), RequestSizeLimit(10600000)]
    public async Task<ArticleFileView> Upload(Guid tenantId, IFormFile file, CancellationToken ct)
    {
        if (file.Length is < 4 or > 10485760)
            throw new ArgumentException("File must not exceed 10 MiB.");
        using var content = new MemoryStream();
        await file.CopyToAsync(content, ct);
        return await sender.Send(new UploadArticleFileCommand(tenantId, file.FileName, file.ContentType, content.ToArray()), ct);
    }

    [HttpGet("uploads/{fileId:guid}")]
    public async Task<IActionResult> Draft(Guid tenantId, Guid fileId, CancellationToken ct) => Download(await sender.Send(new GetDraftArticleFileQuery(tenantId, fileId), ct));
    [HttpGet("{articleId:guid}/files/{fileId:guid}")]
    public async Task<IActionResult> File(Guid tenantId, Guid articleId, Guid fileId, CancellationToken ct) => Download(await sender.Send(new DownloadArticleFileQuery(tenantId, articleId, fileId, true, false), ct));
    [HttpPost("{articleId:guid}/restore")]
    public Task<ArticleResponse> Restore(Guid tenantId, Guid articleId, ArticleTransitionRequest request, CancellationToken ct) => sender.Send(new RestoreArticleCommand(tenantId, articleId, request.Version), ct);
    [HttpDelete("{articleId:guid}")]
    public async Task<IActionResult> Delete(Guid tenantId, Guid articleId, [FromQuery] long version, CancellationToken ct)
    {
        await sender.Send(new DeleteArticleCommand(tenantId, articleId, version), ct);
        return NoContent();
    }

    [HttpGet("{articleId:guid}/revisions")]
    public Task<PageResult<ArticleRevisionSummary>> Revisions(Guid tenantId, Guid articleId, CancellationToken ct, int page = 1) => sender.Send(new GetArticleRevisionsQuery(tenantId, articleId, page), ct);
    [HttpGet("{articleId:guid}/revisions/{revisionId:guid}")]
    public Task<ArticleRevisionView> Revision(Guid tenantId, Guid articleId, Guid revisionId, CancellationToken ct) => sender.Send(new GetArticleRevisionQuery(tenantId, articleId, revisionId), ct);
    [HttpGet("{articleId:guid}/revisions/{revisionId:guid}/files/{fileId:guid}")]
    public async Task<IActionResult> RevisionFile(Guid tenantId, Guid articleId, Guid revisionId, Guid fileId, CancellationToken ct) => Download(await sender.Send(new GetArticleRevisionFileQuery(tenantId, articleId, revisionId, fileId), ct));
    [HttpGet("{articleId:guid}/statistics")]
    public Task<ArticleStatistics> Statistics(Guid tenantId, Guid articleId, CancellationToken ct) => sender.Send(new GetArticleStatisticsQuery(tenantId, articleId), ct);
    private IActionResult Download(ArticleFileDownload file)
    {
        Response.Headers.XContentTypeOptions = "nosniff";
        return base.File(file.Content, file.ContentType, file.FileName);
    }
}

[ApiController, Route("api/tenants/{tenantId:guid}/content/feed/{articleId:guid}")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ArticleReaderActionsController(ISender sender) : ControllerBase
{
    [HttpPost("read")]
    public async Task<IActionResult> Read(Guid tenantId, Guid articleId, CancellationToken ct)
    {
        await sender.Send(new RecordArticleReadCommand(tenantId, articleId), ct);
        return NoContent();
    }

    [HttpGet("files/{fileId:guid}")]
    public async Task<IActionResult> File(Guid tenantId, Guid articleId, Guid fileId, CancellationToken ct)
    {
        var file = await sender.Send(new DownloadArticleFileQuery(tenantId, articleId, fileId, false, false), ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        return base.File(file.Content, file.ContentType, file.FileName);
    }
}

[ApiController, AllowAnonymous, Route("api/public/tenants/{tenantId:guid}/articles/{articleId:guid}")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PublicArticleController(ISender sender) : ControllerBase
{
    [HttpGet]
    public Task<ArticleResponse> Get(Guid tenantId, Guid articleId, CancellationToken ct) => sender.Send(new GetPublicArticleQuery(tenantId, articleId), ct);
    [HttpGet("files/{fileId:guid}")]
    public async Task<IActionResult> File(Guid tenantId, Guid articleId, Guid fileId, CancellationToken ct)
    {
        var file = await sender.Send(new DownloadArticleFileQuery(tenantId, articleId, fileId, false, true), ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        return base.File(file.Content, file.ContentType, file.FileName);
    }
}
