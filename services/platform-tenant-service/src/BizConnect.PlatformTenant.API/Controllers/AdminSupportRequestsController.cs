using MediatR;
using CQRS = BizConnect.PlatformTenant.Application.Features;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Support;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController]
[Route("api/admin/support-requests")]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
public sealed class AdminSupportRequestsController(IMediator mediator, SupportConversationService conversation, SupportRoutingService routing) : ControllerBase
{
    [HttpGet("options")]
    public IEnumerable<SupportCategoryOption> Options() => SupportIssueCatalog.Options(false).Concat(SupportIssueCatalog.Options(true))
        .Where(item => item.Channel != BizConnect.PlatformTenant.Domain.Enums.SupportChannel.BUSINESS_TO_AA).DistinctBy(item => item.Code);
    [HttpGet("{requestId:guid}/context")]
    public async Task<SupportHandlerContext> Context(Guid requestId, CancellationToken ct) =>
        await routing.HandlerContextAsync(await mediator.Send(new CQRS.AdminSupportRequests.Queries.GetById.GetByIdQuery(requestId), ct), ct);
    [HttpGet("{requestId:guid}")]
    public async Task<ActionResult<SupportRequestResponse>> GetById(Guid requestId, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AdminSupportRequests.Queries.GetById.GetByIdQuery(requestId), cancellationToken));

    [HttpPost("{requestId:guid}/start")]
    public async Task<ActionResult<SupportRequestResponse>> Start(Guid requestId, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AdminSupportRequests.Commands.Start.StartCommand(requestId), cancellationToken));

    [HttpPost("{requestId:guid}/resolve")]
    public Task<SupportRequestResponse> Resolve(Guid requestId, SupportReplyInput input, CancellationToken ct) => conversation.ApplyAsync(null, requestId, "RESOLVE", input, ct);

    [HttpPost("{requestId:guid}/request-info")]
    public Task<SupportRequestResponse> RequestInfo(Guid requestId, SupportReplyInput input, CancellationToken ct) => conversation.ApplyAsync(null, requestId, "REQUEST_INFO", input, ct);
    [HttpPost("{requestId:guid}/messages")]
    public Task<SupportRequestResponse> Reply(Guid requestId, SupportReplyInput input, CancellationToken ct) => conversation.ApplyAsync(null, requestId, "REPLY", input, ct);
    [HttpGet("{requestId:guid}/messages")]
    public Task<SupportMessagePage> Messages(Guid requestId, CancellationToken ct, int page = 1, int pageSize = 20) => conversation.MessagesAsync(null, requestId, page, pageSize, ct);
    [HttpPost("{requestId:guid}/attachments"), RequestSizeLimit(2200000)]
    public async Task<SupportAttachmentView> Upload(Guid requestId, IFormFile file, CancellationToken ct)
    {
        if (file.Length > 2097152) throw new BizConnect.PlatformTenant.Application.Common.ApplicationValidationException("Image must be at most 2 MB.");
        using var stream = new MemoryStream(); await file.CopyToAsync(stream, ct);
        return await conversation.UploadAsync(null, requestId, file.FileName, file.ContentType, stream.ToArray(), ct);
    }
    [HttpGet("{requestId:guid}/attachments/{attachmentId:guid}/download")]
    public async Task<IActionResult> Download(Guid requestId, Guid attachmentId, CancellationToken ct)
    { var file = await conversation.DownloadAsync(null, requestId, attachmentId, ct); Response.Headers.XContentTypeOptions = "nosniff"; return File(file.Content,file.ContentType,file.FileName); }

    [HttpPost("{requestId:guid}/access-grants")]
    [ProducesResponseType(typeof(SupportAccessGrantResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<SupportAccessGrantResponse>> GrantAccess(Guid requestId, CreateSupportAccessGrantRequest request, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new CQRS.AdminSupportRequests.Commands.GrantAccess.GrantAccessCommand(requestId, request), cancellationToken);
        return CreatedAtAction(nameof(GetById), new { requestId }, response);
    }

    [HttpPost("{requestId:guid}/access-grants/{grantId:guid}/revoke")]
    public async Task<ActionResult<SupportAccessGrantResponse>> RevokeAccess(Guid requestId, Guid grantId, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AdminSupportRequests.Commands.RevokeAccess.RevokeAccessCommand(requestId, grantId), cancellationToken));
}
