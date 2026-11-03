using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using MediatR;
using CQRS = BizConnect.PlatformTenant.Application.Features;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Features.TenantSupportRequests;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
[ApiController]
[Route("api/admin/support-requests")]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
public sealed class AdminSupportRequestsController(IMediator mediator, MediatR.IMediator conversation) : ControllerBase
{
    [HttpGet("{requestId:guid}")]
    public async Task<ActionResult<SupportRequestResponse>> GetById(Guid requestId, CancellationToken cancellationToken) => Ok(await mediator.Send(new CQRS.AdminSupportRequests.Queries.GetById.GetByIdQuery(requestId), cancellationToken));
    [HttpPost("{requestId:guid}/resolve")]
    public Task<SupportRequestResponse> Resolve(Guid requestId, SupportReplyInput input, CancellationToken ct) => conversation.Send(new BizConnect.PlatformTenant.Application.Features.SupportConversations.Commands.SupportConversationApply.SupportConversationApplyCommand(null, requestId, "RESOLVE", input), ct);
    [HttpPost("{requestId:guid}/messages")]
    public Task<SupportRequestResponse> Reply(Guid requestId, SupportReplyInput input, CancellationToken ct) => conversation.Send(new BizConnect.PlatformTenant.Application.Features.SupportConversations.Commands.SupportConversationApply.SupportConversationApplyCommand(null, requestId, "REPLY", input), ct);
    [HttpGet("{requestId:guid}/messages")]
    public Task<SupportMessagePage> Messages(Guid requestId, CancellationToken ct, int page = 1, int pageSize = 20) => conversation.Send(new BizConnect.PlatformTenant.Application.Features.SupportConversations.Queries.SupportConversationMessages.SupportConversationMessagesQuery(null, requestId, page, pageSize), ct);
    [HttpPost("{requestId:guid}/attachments"), RequestSizeLimit(2200000)]
    public async Task<SupportAttachmentView> Upload(Guid requestId, IFormFile file, CancellationToken ct)
    {
        if (file.Length > 2097152)
            throw new BizConnect.PlatformTenant.Application.Common.ApplicationValidationException("Image must be at most 2 MB.");
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream, ct);
        return await conversation.Send(new BizConnect.PlatformTenant.Application.Features.SupportConversations.Commands.SupportConversationUpload.SupportConversationUploadCommand(null, requestId, file.FileName, file.ContentType, stream.ToArray()), ct);
    }

    [HttpGet("{requestId:guid}/attachments/{attachmentId:guid}/download")]
    public async Task<IActionResult> Download(Guid requestId, Guid attachmentId, CancellationToken ct)
    {
        var file = await conversation.Send(new BizConnect.PlatformTenant.Application.Features.SupportConversations.Queries.SupportConversationDownload.SupportConversationDownloadQuery(null, requestId, attachmentId), ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(file.Content, file.ContentType, file.FileName);
    }
}
