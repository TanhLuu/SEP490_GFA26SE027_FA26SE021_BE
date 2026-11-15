using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Application.Features.Documents;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Documents.Commands.DeleteRegistrationDocument;
using BizConnect.CompanyMembership.Application.Features.Documents.Commands.UploadRegistrationDocument;
using BizConnect.CompanyMembership.Application.Features.Documents.Queries.DownloadApprovedBusinessDocument;
using BizConnect.CompanyMembership.Application.Features.Documents.Queries.DownloadRegistrationDocument;
using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.Documents;
namespace BizConnect.CompanyMembership.API.Controllers;
public sealed class DocumentUploadForm
{
    [Required, Range(0, long.MaxValue)]
    public long? Version { get; init; }

    [Required, StringLength(80)]
    public string DocumentType { get; init; } = "";

    [Required]
    public IFormFile File { get; init; } = null!;
}

[ApiController, Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DocumentFilesController(IMediator mediator) : ControllerBase
{
    private const long MaximumRequestBytes = 10 * 1024 * 1024 + 65536;
    [HttpPost("api/business-registrations/{id:guid}/documents/upload"), RequestSizeLimit(MaximumRequestBytes), RequestFormLimits(MultipartBodyLengthLimit = MaximumRequestBytes)]
    public async Task<IActionResult> RegistrationUpload(Guid id, [FromForm] DocumentUploadForm form, CancellationToken ct)
    {
        using var content = form.File.OpenReadStream();
        return StatusCode(201, await mediator.Send(new UploadRegistrationDocumentCommand(id, form.Version, form.DocumentType, form.File.FileName, form.File.ContentType, content), ct));
    }

    [HttpDelete("api/business-registrations/{id:guid}/documents/{documentId:guid}")]
    public async Task<IActionResult> RegistrationDelete(Guid id, Guid documentId, [FromBody] BizConnect.CompanyMembership.Application.Common.VersionCommand input, CancellationToken ct)
    {
        await mediator.Send(new DeleteRegistrationDocumentCommand(id, documentId, input), ct);
        return NoContent();
    }

    [HttpGet("api/business-registrations/{id:guid}/documents/{documentId:guid}/download")]
    public async Task<IActionResult> RegistrationDownload(Guid id, Guid documentId, CancellationToken ct) => Download(await mediator.Send(new DownloadRegistrationDocumentQuery(id, documentId, false), ct));
    [ProtectedDocumentPages]
    [HttpGet("api/business-registrations/{id:guid}/documents/{documentId:guid}/view")]
    public async Task<IActionResult> RegistrationView(Guid id, Guid documentId, CancellationToken ct) => Preview(await mediator.Send(new DownloadRegistrationDocumentQuery(id, documentId, false), ct));
    [ProtectedDocumentPages]
    [HttpGet("api/admin/business-registrations/{id:guid}/documents/{documentId:guid}/view")]
    public async Task<IActionResult> RegistrationAdminView(Guid id, Guid documentId, CancellationToken ct) => Preview(await mediator.Send(new DownloadRegistrationDocumentQuery(id, documentId, true), ct));
    private FileContentResult Preview(BizConnect.CompanyMembership.Application.Features.Documents.DocumentDownload file)
    {
        BizConnect.CompanyMembership.Application.Common.Rules.Require(file.ContentType is "application/pdf" or "image/png" or "image/jpeg" or "image/webp", 415, "DOCUMENT_PREVIEW_UNSUPPORTED");
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Content-Disposition"] = "inline";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox";
        return File(file.Bytes, file.ContentType);
    }

    [ProtectedDocumentPages(OriginalAllowed = true)] // the Business mobile app downloads the file
    [HttpGet("api/membership-applications/{id:guid}/approved-business-documents/{documentId:guid}/download")]
    public async Task<IActionResult> ApprovedBusinessOwnerDownload(Guid id, Guid documentId, CancellationToken ct) => Download(await mediator.Send(new DownloadApprovedBusinessDocumentQuery(id, documentId, null), ct));
    [ProtectedDocumentPages]
    [HttpGet("api/association/tenants/{tenantId:guid}/membership-applications/{id:guid}/approved-business-documents/{documentId:guid}/view")]
    public async Task<IActionResult> ApprovedBusinessReviewView(Guid tenantId, Guid id, Guid documentId, CancellationToken ct)
    {
        var file = await mediator.Send(new DownloadApprovedBusinessDocumentQuery(id, documentId, tenantId), ct);
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Content-Disposition"] = "inline";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox";
        return File(file.Bytes, file.ContentType);
    }

    private FileContentResult Download(BizConnect.CompanyMembership.Application.Features.Documents.DocumentDownload file)
    {
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox";
        return File(file.Bytes, file.ContentType, file.FileName);
    }
}
