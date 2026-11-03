using BizConnect.CompanyMembership.API.Filters;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeDelete;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeResetPolicy;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeSavePolicy;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeSetActive;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeUpload;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeDocuments;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeDownload;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeLimits;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgePolicy;
using MediatR;
namespace BizConnect.CompanyMembership.API.Controllers;
public sealed class KnowledgeUploadInput
{
    [Required, StringLength(256)]
    public string Title { get; init; } = "";
    public long? Version { get; init; }

    [Required]
    public IFormFile File { get; init; } = null!;
}

[ApiController, Authorize, Route("api/association/knowledge-documents")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AssociationKnowledgeController(MediatR.ISender knowledge) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<KnowledgeDocumentView>> List([FromQuery] Guid tenantId, CancellationToken ct) => knowledge.Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeDocuments.KnowledgeDocumentsQuery(tenantId), ct);
    [HttpGet("{documentId:guid}/download")]
    public async Task<IActionResult> Download(Guid documentId, [FromQuery] Guid tenantId, CancellationToken ct)
    {
        var file = await knowledge.Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeDownload.KnowledgeDownloadQuery(tenantId, documentId), ct);
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(file.Content, file.ContentType, file.FileName);
    }

    [HttpGet("limits")]
    public Task<object> Limits([FromQuery] Guid tenantId, CancellationToken ct) => knowledge.Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeLimits.KnowledgeLimitsQuery(tenantId), ct);
    [HttpPost, ServiceFilter(typeof(KnowledgeUploadBudget))]
    public async Task<KnowledgeDocumentView> Upload([FromQuery] Guid tenantId, [FromForm] KnowledgeUploadInput input, CancellationToken ct)
    {
        await using var stream = input.File.OpenReadStream();
        return await knowledge.Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeUpload.KnowledgeUploadCommand(tenantId, null, null, input.Title, input.File.FileName, input.File.ContentType, input.File.Length, stream), ct);
    }

    [HttpPost("{documentId:guid}/versions"), ServiceFilter(typeof(KnowledgeUploadBudget))]
    public async Task<KnowledgeDocumentView> Replace(Guid documentId, [FromQuery] Guid tenantId, [FromForm] KnowledgeUploadInput input, CancellationToken ct)
    {
        await using var stream = input.File.OpenReadStream();
        return await knowledge.Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeUpload.KnowledgeUploadCommand(tenantId, documentId, input.Version, input.Title, input.File.FileName, input.File.ContentType, input.File.Length, stream), ct);
    }

    [HttpPost("{documentId:guid}/activate")]
    public Task<KnowledgeDocumentView> Activate(Guid documentId, [FromQuery] Guid tenantId, VersionCommand input, CancellationToken ct) => knowledge.Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeSetActive.KnowledgeSetActiveCommand(tenantId, documentId, input.Version ?? throw new BusinessException(400, "VERSION_REQUIRED"), true), ct);
    /// <summary>Permanent deletion (original file, every version, passages and vectors); frees a place in the limit.</summary>
    [HttpPost("{documentId:guid}/purge")]
    public async Task<IActionResult> Purge(Guid documentId, [FromQuery] Guid tenantId, VersionCommand input, CancellationToken ct)
    {
        await knowledge.Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeDelete.KnowledgeDeleteCommand(tenantId, documentId, input.Version ?? throw new BusinessException(400, "VERSION_REQUIRED")), ct);
        return NoContent();
    }

    [HttpDelete("{documentId:guid}")]
    public Task<KnowledgeDocumentView> Deactivate(Guid documentId, [FromQuery] Guid tenantId, VersionCommand input, CancellationToken ct) => knowledge.Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeSetActive.KnowledgeSetActiveCommand(tenantId, documentId, input.Version ?? throw new BusinessException(400, "VERSION_REQUIRED"), false), ct);
}

[ApiController, Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AssociationKnowledgeConfigurationController(MediatR.ISender knowledge) : ControllerBase
{
    [HttpGet("api/association/ai-policy")]
    public Task<AiPolicyView> Policy([FromQuery] Guid tenantId, CancellationToken ct) => knowledge.Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgePolicy.KnowledgePolicyQuery(tenantId, null), ct);
    [HttpPut("api/association/ai-policy")]
    public Task<AiPolicyView> SavePolicy([FromQuery] Guid tenantId, AiPolicyInput input, CancellationToken ct) => knowledge.Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeSavePolicy.KnowledgeSavePolicyCommand(tenantId, input), ct);
    [HttpDelete("api/association/ai-policy")]
    public Task<bool> Reset([FromQuery] Guid tenantId, VersionCommand input, CancellationToken ct) => knowledge.Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeResetPolicy.KnowledgeResetPolicyCommand(tenantId, input.Version ?? throw new BusinessException(400, "VERSION_REQUIRED")), ct);
    [HttpGet("api/companies/{companyId:guid}/tenants/{tenantId:guid}/ai/policy")]
    public Task<AiPolicyView> OwnerPolicy(Guid companyId, Guid tenantId, CancellationToken ct) => knowledge.Send(new BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgePolicy.KnowledgePolicyQuery(tenantId, companyId), ct);
}
