using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Support;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

/// <summary>Business owners' support channel to the platform or a related association; IAM confirms the company owner for every request.</summary>
[ApiController]
[Route("api/companies/{companyId:guid}/support-requests")]
[Authorize(Policy = AuthorizationPolicies.Authenticated)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanySupportRequestsController(CompanySupportService support, SupportRoutingService routing) : ControllerBase
{
    [HttpGet("options")]
    public IReadOnlyList<SupportCategoryOption> Options(Guid companyId) => routing.CompanyOptions(companyId);
    [HttpGet("targets")]
    public Task<SupportTargetPage> Targets(Guid companyId, string category, CancellationToken ct, Guid? recipientTenantId = null, int page = 1) =>
        routing.CompanyTargetsAsync(companyId, category, recipientTenantId, page, ct);
    [HttpGet]
    public Task<PagedResponse<SupportRequestListItemResponse>> List(Guid companyId, CancellationToken ct, int page = 1, int pageSize = 20) =>
        support.ListAsync(companyId, page, pageSize, ct);

    [HttpGet("recipients")]
    public Task<IReadOnlyList<SupportRecipient>> Recipients(Guid companyId, CancellationToken ct) => support.RecipientsAsync(companyId, ct);

    [HttpPost]
    [ProducesResponseType(typeof(SupportRequestResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<SupportRequestResponse>> Create(Guid companyId, CreateSupportRequest request, CancellationToken ct)
    {
        var response = await support.CreateAsync(companyId, request, ct);
        return CreatedAtAction(nameof(GetById), new { companyId, requestId = response.SupportRequestId }, response);
    }

    [HttpGet("{requestId:guid}")]
    public Task<SupportRequestResponse> GetById(Guid companyId, Guid requestId, CancellationToken ct) => support.GetAsync(companyId, requestId, ct);

    [HttpPost("{requestId:guid}/cancel")]
    public Task<SupportRequestResponse> Cancel(Guid companyId, Guid requestId, CancellationToken ct) => support.CancelAsync(companyId, requestId, ct);

    [HttpGet("{requestId:guid}/messages")]
    public Task<SupportMessagePage> Messages(Guid companyId, Guid requestId, CancellationToken ct, int page = 1, int pageSize = 20) =>
        support.MessagesAsync(companyId, requestId, page, pageSize, ct);

    [HttpPost("{requestId:guid}/messages")]
    public Task<SupportRequestResponse> Reply(Guid companyId, Guid requestId, SupportReplyInput input, CancellationToken ct) =>
        support.ApplyAsync(companyId, requestId, "REPLY", input, ct);

    [HttpPost("{requestId:guid}/reopen")]
    public Task<SupportRequestResponse> Reopen(Guid companyId, Guid requestId, SupportReplyInput input, CancellationToken ct) =>
        support.ApplyAsync(companyId, requestId, "REOPEN", input, ct);

    [HttpPost("{requestId:guid}/confirm")]
    public Task<SupportRequestResponse> Confirm(Guid companyId, Guid requestId, SupportConfirmInput input, CancellationToken ct) =>
        support.ApplyAsync(companyId, requestId, "CONFIRM", new(input.ClientRequestId, input.Version, "Doanh nghiệp xác nhận vấn đề đã được giải quyết."), ct);

    [HttpPost("{requestId:guid}/attachments"), RequestSizeLimit(2200000)]
    public async Task<SupportAttachmentView> Upload(Guid companyId, Guid requestId, IFormFile file, CancellationToken ct)
    {
        if (file.Length > 2097152) throw new BizConnect.PlatformTenant.Application.Common.ApplicationValidationException("Image must be at most 2 MB.");
        using var stream = new MemoryStream(); await file.CopyToAsync(stream, ct);
        return await support.UploadAsync(companyId, requestId, file.FileName, file.ContentType, stream.ToArray(), ct);
    }

    [HttpGet("{requestId:guid}/attachments/{attachmentId:guid}/download")]
    public async Task<IActionResult> Download(Guid companyId, Guid requestId, Guid attachmentId, CancellationToken ct)
    {
        var file = await support.DownloadAsync(companyId, requestId, attachmentId, ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(file.Content, file.ContentType, file.FileName);
    }
}
