

using MediatR;
using CQRS = BizConnect.PlatformTenant.Application.Features;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.API.Support;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
[ApiController]
[Route("api/tenants/{tenantId:guid}/support-requests")]
[Authorize(Policy = AuthorizationPolicies.TenantScopedOperator)]
public sealed class TenantSupportRequestsController(IMediator mediator, MediatR.IMediator conversation) : ControllerBase
{
    [HttpGet("{requestId:guid}/messages")]
    public Task<SupportMessagePage> Messages(Guid tenantId, Guid requestId, CancellationToken ct, int page = 1, int pageSize = 20) => conversation.Send(new BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetSupportConversationMessages.GetSupportConversationMessagesQuery(tenantId, requestId, page, pageSize), ct);
    [HttpPost("{requestId:guid}/messages")]
    public Task<SupportRequestResponse> Reply(Guid tenantId, Guid requestId, SupportReplyInput input, CancellationToken ct) => conversation.Send(new BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.ApplySupportConversationAction.ApplySupportConversationActionCommand(tenantId, requestId, "REPLY", input), ct);
    [HttpPost("{requestId:guid}/reopen")]
    public Task<SupportRequestResponse> Reopen(Guid tenantId, Guid requestId, SupportReplyInput input, CancellationToken ct) => conversation.Send(new BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.ApplySupportConversationAction.ApplySupportConversationActionCommand(tenantId, requestId, "REOPEN", input), ct);
    [HttpPost("{requestId:guid}/attachments"), RequestSizeLimit(2200000)]
    public async Task<SupportAttachmentView> Upload(Guid tenantId, Guid requestId, IFormFile file, CancellationToken ct)
    {
        if (file.Length > 2097152)
            throw new BizConnect.PlatformTenant.Application.Common.ApplicationValidationException("Image must be at most 2 MB.");
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream, ct);
        return await conversation.Send(new BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.UploadSupportConversationAttachment.UploadSupportConversationAttachmentCommand(tenantId, requestId, file.FileName, file.ContentType, stream.ToArray()), ct);
    }

    [HttpGet("{requestId:guid}/attachments/{attachmentId:guid}/download")]
    public async Task<IActionResult> Download(Guid tenantId, Guid requestId, Guid attachmentId, CancellationToken ct)
    {
        var file = await conversation.Send(new BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.DownloadSupportConversationAttachment.DownloadSupportConversationAttachmentQuery(tenantId, requestId, attachmentId), ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(file.Content, file.ContentType, file.FileName);
    }

    [HttpPost]
    [ProducesResponseType(typeof(SupportRequestResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<SupportRequestResponse>> Create(Guid tenantId, CreateSupportRequest request, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new CQRS.SupportRequests.Commands.CreateTenantSupportRequest.CreateTenantSupportRequestCommand(tenantId, request), cancellationToken);
        return CreatedAtAction(nameof(GetById), new { tenantId, requestId = response.SupportRequestId }, response);
    }

    [HttpPost("with-files"), Consumes("multipart/form-data"), RequestSizeLimit(7340032)]
    [ProducesResponseType(typeof(SupportRequestResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<SupportRequestResponse>> CreateWithFiles(Guid tenantId, [FromForm] SupportCreateForm form, CancellationToken ct)
    {
        var response = await mediator.Send(new CQRS.SupportRequests.Commands.CreateTenantSupportRequest.CreateTenantSupportRequestCommand(tenantId, await form.ToRequestAsync(ct)), ct);
        return CreatedAtAction(nameof(GetById), new { tenantId, requestId = response.SupportRequestId }, response);
    }

    [HttpGet("{requestId:guid}")]
    public async Task<ActionResult<SupportRequestResponse>> GetById(Guid tenantId, Guid requestId, CancellationToken cancellationToken) => Ok(await mediator.Send(new CQRS.SupportRequests.Queries.GetTenantSupportRequest.GetTenantSupportRequestQuery(tenantId, requestId), cancellationToken));
}
