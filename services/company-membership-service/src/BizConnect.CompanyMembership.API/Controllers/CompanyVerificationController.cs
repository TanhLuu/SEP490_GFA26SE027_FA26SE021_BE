using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.CompanyMembership.API.Controllers;

public sealed class VerificationUploadForm
{
    [Required, Range(0, long.MaxValue)] public long? Version { get; init; }
    [Required, StringLength(80)] public string DocumentType { get; init; } = "";
    [Required] public IFormFile File { get; init; } = null!;
}

/// <summary>The owner's side of verification cases: change requests and answers to the platform's reverification.</summary>
[ApiController, Authorize, Route("api/companies/{companyId:guid}"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyVerificationController(IMediator mediator) : ControllerBase
{
    private const long MaximumUploadBytes = 10 * 1024 * 1024 + 65536;

    [HttpGet("verification-cases")]
    public Task<IReadOnlyList<VerificationCaseView>> List(Guid companyId, CancellationToken ct) => mediator.Send(new ListMyVerificationCases(companyId), ct);
    [HttpGet("verification-cases/{caseId:guid}")]
    public Task<VerificationCaseView> Get(Guid companyId, Guid caseId, CancellationToken ct) => mediator.Send(new GetMyVerificationCase(companyId, caseId), ct);
    [HttpPost("change-requests"), RequestSizeLimit(65536)]
    public async Task<ActionResult<VerificationCaseView>> Create(Guid companyId, ChangeRequestInput input, CancellationToken ct) =>
        StatusCode(201, await mediator.Send(new CreateChangeRequest(companyId, input), ct));
    [HttpPut("change-requests/{caseId:guid}"), RequestSizeLimit(65536)]
    public Task<VerificationCaseView> Update(Guid companyId, Guid caseId, ChangeRequestUpdateInput input, CancellationToken ct) =>
        mediator.Send(new UpdateChangeRequest(companyId, caseId, input), ct);
    [HttpPost("verification-cases/{caseId:guid}/submit")]
    public Task<VerificationCaseView> Submit(Guid companyId, Guid caseId, VersionCommand input, CancellationToken ct) =>
        mediator.Send(new SubmitVerificationCase(companyId, caseId, input), ct);
    [HttpPost("verification-cases/{caseId:guid}/cancel")]
    public Task<VerificationCaseView> Cancel(Guid companyId, Guid caseId, VersionCommand input, CancellationToken ct) =>
        mediator.Send(new CancelChangeRequest(companyId, caseId, input), ct);
    [HttpPost("verification-cases/{caseId:guid}/recall")]
    public Task<VerificationCaseView> Recall(Guid companyId, Guid caseId, VersionCommand input, CancellationToken ct) =>
        mediator.Send(new RecallChangeRequest(companyId, caseId, input), ct);
    [HttpPost("verification-cases/{caseId:guid}/documents/upload"), RequestSizeLimit(MaximumUploadBytes),
     RequestFormLimits(MultipartBodyLengthLimit = MaximumUploadBytes)]
    public async Task<ActionResult<CompanyVerificationDocument>> Upload(Guid companyId, Guid caseId, [FromForm] VerificationUploadForm form, CancellationToken ct)
    {
        using var content = form.File.OpenReadStream();
        return StatusCode(201, await mediator.Send(new UploadVerificationDocument(companyId, caseId, form.Version, form.DocumentType,
            form.File.FileName, form.File.ContentType, content), ct));
    }
    [HttpDelete("verification-cases/{caseId:guid}/documents/{documentId:guid}")]
    public async Task<IActionResult> DeleteDocument(Guid companyId, Guid caseId, Guid documentId, [FromBody] VersionCommand input, CancellationToken ct)
    {
        await mediator.Send(new DeleteVerificationDocument(companyId, caseId, documentId, input), ct);
        return NoContent();
    }
    [HttpGet("verification-cases/{caseId:guid}/documents/{documentId:guid}/view")]
    public async Task<IActionResult> View(Guid companyId, Guid caseId, Guid documentId, CancellationToken ct) =>
        VerificationFiles.Preview(this, await mediator.Send(new DownloadVerificationDocument(caseId, documentId, companyId), ct));
    [HttpGet("profile-changes")]
    public Task<IReadOnlyList<ProfileChangeView>> ProfileChanges(Guid companyId, CancellationToken ct) => mediator.Send(new ListProfileChanges(companyId, false), ct);
    [HttpGet("change-requests/document-types")]
    public Task<IReadOnlyList<DocumentTypeRequirement>> ChangeDocumentTypes(Guid companyId, CancellationToken ct) =>
        mediator.Send(new ListChangeDocumentTypes(companyId), ct);
}

/// <summary>The platform's verification queue and decisions (Super Admin).</summary>
[ApiController, Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None), RequestSizeLimit(65536)]
public sealed class AdminVerificationController(IMediator mediator) : ControllerBase
{
    [HttpGet("api/admin/verification-cases")]
    public Task<VerificationCasePage> List(CancellationToken ct, [FromQuery] VerificationCaseKind? kind = null, [FromQuery] VerificationCaseStatus? status = null,
        [FromQuery] bool overdue = false, [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        [FromQuery] Guid? companyId = null, [FromQuery] bool review = false) =>
        mediator.Send(new ListVerificationCases(kind, status, overdue, search, page, pageSize, companyId, review), ct);
    [HttpGet("api/admin/verification-cases/counts")]
    public Task<VerificationQueueCounts> Counts(CancellationToken ct) => mediator.Send(new CountVerificationCases(), ct);
    [HttpGet("api/admin/verification-cases/{caseId:guid}")]
    public Task<VerificationCaseView> Get(Guid caseId, CancellationToken ct) => mediator.Send(new GetVerificationCase(caseId), ct);
    // "action" is a reserved route value in ASP.NET Core; the decision segment uses its own name.
    [HttpPost("api/admin/verification-cases/{caseId:guid}/{decision:regex(^(start-review|approve|reject|withdraw)$)}")]
    public Task<VerificationCaseView> Review(Guid caseId, string decision, VerificationDecisionInput input, CancellationToken ct) =>
        mediator.Send(new ReviewVerificationCase(caseId, decision, input), ct);
    [HttpPost("api/admin/verification-cases/{caseId:guid}/request-more-info")]
    public Task<VerificationCaseView> MoreInfo(Guid caseId, VerificationMoreInfoInput input, CancellationToken ct) =>
        mediator.Send(new RequestVerificationInfo(caseId, input), ct);
    [HttpGet("api/admin/verification-cases/{caseId:guid}/documents/{documentId:guid}/view")]
    public async Task<IActionResult> View(Guid caseId, Guid documentId, CancellationToken ct) =>
        VerificationFiles.Preview(this, await mediator.Send(new DownloadVerificationDocument(caseId, documentId, null), ct));
    [HttpPost("api/admin/companies/{companyId:guid}/reverification")]
    public async Task<ActionResult<VerificationCaseView>> Reverify(Guid companyId, ReverificationInput input, CancellationToken ct) =>
        StatusCode(201, await mediator.Send(new OpenReverification(companyId, input), ct));
    [HttpGet("api/admin/companies/{companyId:guid}/profile-changes")]
    public Task<IReadOnlyList<ProfileChangeView>> ProfileChanges(Guid companyId, CancellationToken ct) => mediator.Send(new ListProfileChanges(companyId, true), ct);
}

internal static class VerificationFiles
{
    /// <summary>Inline preview in a sandbox; anything other than PDF or an image is downloaded instead.</summary>
    public static IActionResult Preview(ControllerBase controller, DocumentDownload file)
    {
        var response = controller.Response;
        response.Headers["X-Content-Type-Options"] = "nosniff";
        response.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox";
        if (file.ContentType is "application/pdf" or "image/png" or "image/jpeg" or "image/webp")
        {
            response.Headers["Content-Disposition"] = "inline";
            return controller.File(file.Bytes, file.ContentType);
        }
        return controller.File(file.Bytes, file.ContentType, file.FileName);
    }
}
