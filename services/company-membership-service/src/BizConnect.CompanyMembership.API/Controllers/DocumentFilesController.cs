using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Application.Features.Documents;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.CompanyMembership.API.Controllers;
public sealed class DocumentUploadForm
{
    [Required, Range(0, long.MaxValue)] public long? Version { get; init; }
    [Required, StringLength(80)] public string DocumentType { get; init; } = "";
    public Guid? ApplicationRequirementId { get; init; }
    [Required] public IFormFile File { get; init; } = null!;
}
[ApiController, Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DocumentFilesController(IMediator mediator) : ControllerBase
{
    private const long MaximumRequestBytes = 10 * 1024 * 1024 + 65536;
    [HttpPost("api/business-registrations/{id:guid}/documents/upload"), RequestSizeLimit(MaximumRequestBytes), RequestFormLimits(MultipartBodyLengthLimit = MaximumRequestBytes)]
    public async Task<IActionResult> RegistrationUpload(Guid id, [FromForm] DocumentUploadForm form, CancellationToken ct)
    {
        using var content = form.File.OpenReadStream();
        return StatusCode(201, await mediator.Send(new UploadRegistrationDocument(id, form.Version, form.DocumentType, form.File.FileName, form.File.ContentType, content), ct));
    }
    [HttpGet("api/business-registrations/{id:guid}/documents/{documentId:guid}/download")]
    public async Task<IActionResult> RegistrationDownload(Guid id, Guid documentId, CancellationToken ct) => Download(await mediator.Send(new DownloadRegistrationDocument(id, documentId, false), ct));
    [HttpGet("api/admin/business-registrations/{id:guid}/documents/{documentId:guid}/download")]
    public async Task<IActionResult> RegistrationAdminDownload(Guid id, Guid documentId, CancellationToken ct) => Download(await mediator.Send(new DownloadRegistrationDocument(id, documentId, true), ct));
    [HttpPost("api/membership-applications/{id:guid}/documents/upload"), RequestSizeLimit(MaximumRequestBytes), RequestFormLimits(MultipartBodyLengthLimit = MaximumRequestBytes)]
    public Task<IActionResult> MembershipUpload(Guid id, [FromForm] DocumentUploadForm form, CancellationToken ct) => Upload(id, null, form, ct);
    [HttpPut("api/membership-applications/{id:guid}/documents/{documentId:guid}/upload"), RequestSizeLimit(MaximumRequestBytes), RequestFormLimits(MultipartBodyLengthLimit = MaximumRequestBytes)]
    public Task<IActionResult> MembershipReplace(Guid id, Guid documentId, [FromForm] DocumentUploadForm form, CancellationToken ct) => Upload(id, documentId, form, ct);
    private async Task<IActionResult> Upload(Guid id, Guid? documentId, DocumentUploadForm form, CancellationToken ct)
    {
        using var content = form.File.OpenReadStream();
        var result = await mediator.Send(new UploadMembershipDocument(id, documentId, form.Version, form.ApplicationRequirementId, form.DocumentType, form.File.FileName, form.File.ContentType, content), ct);
        return StatusCode(documentId is null ? 201 : 200, result);
    }
    [HttpGet("api/membership-applications/{id:guid}/documents/{documentId:guid}/download")]
    public async Task<IActionResult> MembershipDownload(Guid id, Guid documentId, CancellationToken ct) => Download(await mediator.Send(new DownloadMembershipDocument(id, documentId, null), ct));
    [HttpGet("api/association/tenants/{tenantId:guid}/membership-applications/{id:guid}/documents/{documentId:guid}/download")]
    public async Task<IActionResult> MembershipReviewDownload(Guid tenantId, Guid id, Guid documentId, CancellationToken ct) => Download(await mediator.Send(new DownloadMembershipDocument(id, documentId, tenantId), ct));
    private FileContentResult Download(Application.Business.DocumentDownload file)
    {
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox";
        return File(file.Bytes, file.ContentType, file.FileName);
    }
}
