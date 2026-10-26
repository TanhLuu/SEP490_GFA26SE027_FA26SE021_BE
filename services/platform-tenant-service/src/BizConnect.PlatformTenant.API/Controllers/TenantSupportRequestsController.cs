using MediatR;
using CQRS = BizConnect.PlatformTenant.Application.Features;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Support;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController]
[Route("api/tenants/{tenantId:guid}/support-requests")]
[Authorize(Policy = AuthorizationPolicies.TenantScopedOperator)]
public sealed class TenantSupportRequestsController(IMediator mediator, SupportConversationService conversation, SupportRoutingService routing) : ControllerBase
{
    [HttpGet("options")]
    public IReadOnlyList<SupportCategoryOption> Options(Guid tenantId) => routing.TenantOptions(tenantId);
    [HttpGet("targets")]
    public Task<SupportTargetPage> Targets(Guid tenantId, string category, CancellationToken ct, int page = 1) => routing.TenantTargetsAsync(tenantId, category, page, ct);
    [HttpGet("{requestId:guid}/messages")]
    public Task<SupportMessagePage> Messages(Guid tenantId, Guid requestId, CancellationToken ct, int page = 1, int pageSize = 20) => conversation.MessagesAsync(tenantId, requestId, page, pageSize, ct);
    [HttpPost("{requestId:guid}/messages")]
    public Task<SupportRequestResponse> Reply(Guid tenantId, Guid requestId, SupportReplyInput input, CancellationToken ct) => conversation.ApplyAsync(tenantId, requestId, "REPLY", input, ct);
    [HttpPost("{requestId:guid}/reopen")]
    public Task<SupportRequestResponse> Reopen(Guid tenantId, Guid requestId, SupportReplyInput input, CancellationToken ct) => conversation.ApplyAsync(tenantId, requestId, "REOPEN", input, ct);
    [HttpPost("{requestId:guid}/confirm")]
    public Task<SupportRequestResponse> Confirm(Guid tenantId, Guid requestId, SupportConfirmInput input, CancellationToken ct) =>
        conversation.ApplyAsync(tenantId, requestId, "CONFIRM", new(input.ClientRequestId,input.Version,"Hiệp hội xác nhận vấn đề đã được giải quyết."), ct);
    [HttpPost("{requestId:guid}/attachments"), RequestSizeLimit(2200000)]
    public async Task<SupportAttachmentView> Upload(Guid tenantId, Guid requestId, IFormFile file, CancellationToken ct)
    {
        if (file.Length > 2097152) throw new BizConnect.PlatformTenant.Application.Common.ApplicationValidationException("Image must be at most 2 MB.");
        using var stream = new MemoryStream(); await file.CopyToAsync(stream, ct);
        return await conversation.UploadAsync(tenantId, requestId, file.FileName, file.ContentType, stream.ToArray(), ct);
    }
    [HttpGet("{requestId:guid}/attachments/{attachmentId:guid}/download")]
    public async Task<IActionResult> Download(Guid tenantId, Guid requestId, Guid attachmentId, CancellationToken ct)
    { var file = await conversation.DownloadAsync(tenantId, requestId, attachmentId, ct); Response.Headers.XContentTypeOptions = "nosniff"; return File(file.Content,file.ContentType,file.FileName); }
    [HttpPost]
    [ProducesResponseType(typeof(SupportRequestResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<SupportRequestResponse>> Create(Guid tenantId, CreateSupportRequest request, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new CQRS.TenantSupportRequests.Commands.Create.CreateCommand(tenantId, request), cancellationToken);
        return CreatedAtAction(nameof(GetById), new { tenantId, requestId = response.SupportRequestId }, response);
    }

    [HttpGet("{requestId:guid}")]
    public async Task<ActionResult<SupportRequestResponse>> GetById(Guid tenantId, Guid requestId, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.TenantSupportRequests.Queries.GetById.GetByIdQuery(tenantId, requestId), cancellationToken));

    [HttpPost("{requestId:guid}/cancel")]
    public async Task<ActionResult<SupportRequestResponse>> Cancel(Guid tenantId, Guid requestId, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.TenantSupportRequests.Commands.Cancel.CancelCommand(tenantId, requestId), cancellationToken));
}
