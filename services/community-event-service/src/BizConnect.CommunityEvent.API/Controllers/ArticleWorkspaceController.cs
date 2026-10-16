using BizConnect.CommunityEvent.Application.Content;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CommunityEvent.API.Controllers;

[ApiController, Route("api/tenants/{tenantId:guid}/articles")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ArticleWorkspaceController(ArticleWorkspaceService workspace) : ControllerBase
{
    [HttpPost("uploads"), RequestSizeLimit(10600000)]
    public async Task<ArticleFileView> Upload(Guid tenantId, IFormFile file, CancellationToken ct)
    {
        if (file.Length is < 4 or > 10485760) throw new ArgumentException("File must not exceed 10 MiB.");
        using var content = new MemoryStream(); await file.CopyToAsync(content,ct);
        return await workspace.UploadAsync(tenantId,file.FileName,file.ContentType,content.ToArray(),ct);
    }
    [HttpGet("uploads/{fileId:guid}")]
    public async Task<IActionResult> Draft(Guid tenantId, Guid fileId, CancellationToken ct) =>
        Download(await workspace.DraftFileAsync(tenantId,fileId,ct));
    [HttpGet("{articleId:guid}/files/{fileId:guid}")]
    public async Task<IActionResult> File(Guid tenantId, Guid articleId, Guid fileId, CancellationToken ct) =>
        Download(await workspace.DownloadAsync(tenantId,articleId,fileId,true,false,ct));
    [HttpPost("{articleId:guid}/restore")]
    public Task<ArticleResponse> Restore(Guid tenantId, Guid articleId, ArticleTransitionRequest request, CancellationToken ct) =>
        workspace.RestoreAsync(tenantId,articleId,request.Version,ct);
    [HttpDelete("{articleId:guid}")]
    public async Task<IActionResult> Delete(Guid tenantId, Guid articleId, [FromQuery] long version, CancellationToken ct)
    { await workspace.DeleteAsync(tenantId,articleId,version,ct); return NoContent(); }
    [HttpGet("{articleId:guid}/revisions")]
    public Task<IReadOnlyList<ArticleRevisionSummary>> Revisions(Guid tenantId, Guid articleId, CancellationToken ct, int page = 1) =>
        workspace.RevisionsAsync(tenantId,articleId,page,ct);
    [HttpGet("{articleId:guid}/revisions/{revisionId:guid}")]
    public Task<ArticleRevisionView> Revision(Guid tenantId, Guid articleId, Guid revisionId, CancellationToken ct) => workspace.RevisionAsync(tenantId,articleId,revisionId,ct);
    [HttpGet("{articleId:guid}/statistics")]
    public Task<ArticleStatistics> Statistics(Guid tenantId, Guid articleId, CancellationToken ct) => workspace.StatisticsAsync(tenantId,articleId,ct);
    private IActionResult Download(ArticleFileDownload file)
    { Response.Headers.XContentTypeOptions = "nosniff"; return base.File(file.Content,file.ContentType,file.FileName); }
}

[ApiController, Route("api/tenants/{tenantId:guid}/content/feed/{articleId:guid}")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ArticleReaderActionsController(ArticleWorkspaceService workspace) : ControllerBase
{
    [HttpPost("read")]
    public async Task<IActionResult> Read(Guid tenantId, Guid articleId, CancellationToken ct)
    { await workspace.ReadAsync(tenantId,articleId,ct); return NoContent(); }
    [HttpGet("files/{fileId:guid}")]
    public async Task<IActionResult> File(Guid tenantId, Guid articleId, Guid fileId, CancellationToken ct)
    {
        var file = await workspace.DownloadAsync(tenantId,articleId,fileId,false,false,ct);
        Response.Headers.XContentTypeOptions = "nosniff"; return base.File(file.Content,file.ContentType,file.FileName);
    }
}

[ApiController, AllowAnonymous, Route("api/public/tenants/{tenantId:guid}/articles/{articleId:guid}")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PublicArticleController(ArticleWorkspaceService workspace) : ControllerBase
{
    [HttpGet]
    public async Task<ArticleResponse> Get(Guid tenantId, Guid articleId, CancellationToken ct) =>
        ArticleResponse.From(await workspace.ReadableAsync(tenantId,articleId,false,true,ct));
    [HttpGet("files/{fileId:guid}")]
    public async Task<IActionResult> File(Guid tenantId, Guid articleId, Guid fileId, CancellationToken ct)
    {
        var file = await workspace.DownloadAsync(tenantId,articleId,fileId,false,true,ct);
        Response.Headers.XContentTypeOptions = "nosniff"; return base.File(file.Content,file.ContentType,file.FileName);
    }
}
