using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.API.Support;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Features.TenantSupportRequests;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
/// <summary>Business owners' support channel to the platform or a related association; IAM confirms the company owner for every request.</summary>
[ApiController]
[Route("api/companies/{companyId:guid}/support-requests")]
[Authorize(Policy = AuthorizationPolicies.Authenticated)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanySupportRequestsController(MediatR.IMediator support) : ControllerBase
{
    [HttpGet]
    public Task<PagedResponse<SupportRequestListItemResponse>> List(Guid companyId, CancellationToken ct, int page = 1, int pageSize = 20) => support.Send(new BizConnect.PlatformTenant.Application.Features.CompanySupport.Queries.CompanySupportList.CompanySupportListQuery(companyId, page, pageSize), ct);
    [HttpGet("recipients")]
    public Task<IReadOnlyList<SupportRecipient>> Recipients(Guid companyId, CancellationToken ct) => support.Send(new BizConnect.PlatformTenant.Application.Features.CompanySupport.Queries.CompanySupportRecipients.CompanySupportRecipientsQuery(companyId), ct);
    [HttpPost]
    [ProducesResponseType(typeof(SupportRequestResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<SupportRequestResponse>> Create(Guid companyId, CreateSupportRequest request, CancellationToken ct)
    {
        var response = await support.Send(new BizConnect.PlatformTenant.Application.Features.CompanySupport.Commands.CompanySupportCreate.CompanySupportCreateCommand(companyId, request), ct);
        return CreatedAtAction(nameof(GetById), new { companyId, requestId = response.SupportRequestId }, response);
    }

    [HttpPost("with-files"), Consumes("multipart/form-data"), RequestSizeLimit(7340032)]
    [ProducesResponseType(typeof(SupportRequestResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<SupportRequestResponse>> CreateWithFiles(Guid companyId, [FromForm] SupportCreateForm form, CancellationToken ct)
    {
        var response = await support.Send(new BizConnect.PlatformTenant.Application.Features.CompanySupport.Commands.CompanySupportCreate.CompanySupportCreateCommand(companyId, await form.ToRequestAsync(ct)), ct);
        return CreatedAtAction(nameof(GetById), new { companyId, requestId = response.SupportRequestId }, response);
    }

    [HttpGet("{requestId:guid}")]
    public Task<SupportRequestResponse> GetById(Guid companyId, Guid requestId, CancellationToken ct) => support.Send(new BizConnect.PlatformTenant.Application.Features.CompanySupport.Queries.CompanySupportGet.CompanySupportGetQuery(companyId, requestId), ct);
    [HttpGet("{requestId:guid}/messages")]
    public Task<SupportMessagePage> Messages(Guid companyId, Guid requestId, CancellationToken ct, int page = 1, int pageSize = 20) => support.Send(new BizConnect.PlatformTenant.Application.Features.CompanySupport.Queries.CompanySupportMessages.CompanySupportMessagesQuery(companyId, requestId, page, pageSize), ct);
    [HttpPost("{requestId:guid}/messages")]
    public Task<SupportRequestResponse> Reply(Guid companyId, Guid requestId, SupportReplyInput input, CancellationToken ct) => support.Send(new BizConnect.PlatformTenant.Application.Features.CompanySupport.Commands.CompanySupportApply.CompanySupportApplyCommand(companyId, requestId, "REPLY", input), ct);
    [HttpPost("{requestId:guid}/reopen")]
    public Task<SupportRequestResponse> Reopen(Guid companyId, Guid requestId, SupportReplyInput input, CancellationToken ct) => support.Send(new BizConnect.PlatformTenant.Application.Features.CompanySupport.Commands.CompanySupportApply.CompanySupportApplyCommand(companyId, requestId, "REOPEN", input), ct);
    [HttpPost("{requestId:guid}/attachments"), RequestSizeLimit(2200000)]
    public async Task<SupportAttachmentView> Upload(Guid companyId, Guid requestId, IFormFile file, CancellationToken ct)
    {
        if (file.Length > SupportFiles.MaxBytes)
            throw new BizConnect.PlatformTenant.Application.Common.ApplicationValidationException("File must be at most 2 MB.");
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream, ct);
        return await support.Send(new BizConnect.PlatformTenant.Application.Features.CompanySupport.Commands.CompanySupportUpload.CompanySupportUploadCommand(companyId, requestId, file.FileName, file.ContentType, stream.ToArray()), ct);
    }

    [HttpGet("{requestId:guid}/attachments/{attachmentId:guid}/download")]
    public async Task<IActionResult> Download(Guid companyId, Guid requestId, Guid attachmentId, CancellationToken ct)
    {
        var file = await support.Send(new BizConnect.PlatformTenant.Application.Features.CompanySupport.Queries.CompanySupportDownload.CompanySupportDownloadQuery(companyId, requestId, attachmentId), ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(file.Content, file.ContentType, file.FileName);
    }
}
