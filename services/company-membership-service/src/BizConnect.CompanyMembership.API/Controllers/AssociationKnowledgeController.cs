using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace BizConnect.CompanyMembership.API.Controllers;

public sealed class KnowledgeUploadInput
{
    [Required, StringLength(256)] public string Title { get; init; } = "";
    public long? Version { get; init; }
    [Required] public IFormFile File { get; init; } = null!;
}
public sealed class KnowledgeUploadBudget(AssociationKnowledgeOptions options, IBusinessActor actor) : IAsyncResourceFilter
{
    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var request = context.HttpContext.Request;
        Rules.Require(request.Query["tenantId"].Count == 1 && Guid.TryParse(request.Query["tenantId"], out _),
            400, "INVALID_TENANT_ID");
        await actor.AssociationAsync(Guid.Parse(request.Query["tenantId"]!), context.HttpContext.RequestAborted);
        var maximum = checked(options.MaxFileBytes + options.RequestOverheadBytes);
        Rules.Require(request.ContentLength is null || request.ContentLength <= maximum, 413, "KNOWLEDGE_DOCUMENT_FILE_TOO_LARGE");
        var feature = context.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (feature is { IsReadOnly: false }) feature.MaxRequestBodySize = maximum;
        context.HttpContext.Features.Set<IFormFeature>(new FormFeature(request, new FormOptions { MultipartBodyLengthLimit = options.MaxFileBytes }));
        await next();
    }
}

[ApiController, Authorize, Route("api/association/knowledge-documents")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AssociationKnowledgeController(AssociationKnowledgeService knowledge) : ControllerBase
{
    [HttpGet] public Task<IReadOnlyList<KnowledgeDocumentView>> List([FromQuery] Guid tenantId, CancellationToken ct) =>
        knowledge.DocumentsAsync(tenantId, ct);
    [HttpGet("{documentId:guid}/download")]
    public async Task<IActionResult> Download(Guid documentId, [FromQuery] Guid tenantId, CancellationToken ct)
    {
        var file = await knowledge.DownloadAsync(tenantId, documentId, ct);
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(file.Content, file.ContentType, file.FileName);
    }
    [HttpGet("limits")] public Task<object> Limits([FromQuery] Guid tenantId, CancellationToken ct) => knowledge.LimitsAsync(tenantId, ct);
    [HttpPost, ServiceFilter(typeof(KnowledgeUploadBudget))]
    public async Task<AssociationKnowledgeDocument> Upload([FromQuery] Guid tenantId, [FromForm] KnowledgeUploadInput input, CancellationToken ct)
    {
        await using var stream = input.File.OpenReadStream();
        return await knowledge.UploadAsync(tenantId, null, null, input.Title, input.File.FileName,
            input.File.ContentType, input.File.Length, stream, ct);
    }
    [HttpPost("{documentId:guid}/versions"), ServiceFilter(typeof(KnowledgeUploadBudget))]
    public async Task<AssociationKnowledgeDocument> Replace(Guid documentId, [FromQuery] Guid tenantId, [FromForm] KnowledgeUploadInput input, CancellationToken ct)
    {
        await using var stream = input.File.OpenReadStream();
        return await knowledge.UploadAsync(tenantId, documentId, input.Version, input.Title, input.File.FileName,
            input.File.ContentType, input.File.Length, stream, ct);
    }
    [HttpPost("{documentId:guid}/activate")] public Task<AssociationKnowledgeDocument> Activate(Guid documentId, [FromQuery] Guid tenantId, VersionCommand input, CancellationToken ct) =>
        knowledge.SetActiveAsync(tenantId, documentId, input.Version ?? throw new BusinessException(400, "VERSION_REQUIRED"), true, ct);
    /// <summary>Permanent deletion (original file, every version, passages and vectors); frees a place in the limit.</summary>
    [HttpPost("{documentId:guid}/purge")]
    public async Task<IActionResult> Purge(Guid documentId, [FromQuery] Guid tenantId, VersionCommand input, CancellationToken ct)
    {
        await knowledge.DeleteAsync(tenantId, documentId, input.Version ?? throw new BusinessException(400, "VERSION_REQUIRED"), ct);
        return NoContent();
    }
    [HttpDelete("{documentId:guid}")] public Task<AssociationKnowledgeDocument> Deactivate(Guid documentId, [FromQuery] Guid tenantId, VersionCommand input, CancellationToken ct) =>
        knowledge.SetActiveAsync(tenantId, documentId, input.Version ?? throw new BusinessException(400, "VERSION_REQUIRED"), false, ct);
}

[ApiController, Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AssociationKnowledgeConfigurationController(AssociationKnowledgeService knowledge) : ControllerBase
{
    [HttpGet("api/association/ai-policy")] public Task<AiPolicyView> Policy([FromQuery] Guid tenantId, CancellationToken ct) => knowledge.PolicyAsync(tenantId, null, ct);
    [HttpPut("api/association/ai-policy")] public Task<AiPolicyView> SavePolicy([FromQuery] Guid tenantId, AiPolicyInput input, CancellationToken ct) => knowledge.SavePolicyAsync(tenantId, input, ct);
    [HttpDelete("api/association/ai-policy")] public Task<bool> Reset([FromQuery] Guid tenantId, VersionCommand input, CancellationToken ct) =>
        knowledge.ResetPolicyAsync(tenantId, input.Version ?? throw new BusinessException(400, "VERSION_REQUIRED"), ct);
    [HttpGet("api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/policy")]
    public Task<AiPolicyView> OwnerPolicy(Guid companyId, Guid tenantId, CancellationToken ct) => knowledge.PolicyAsync(tenantId, companyId, ct);
}
