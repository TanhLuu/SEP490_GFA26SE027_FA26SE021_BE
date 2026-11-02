using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Features.TenantSupportRequests;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
[ApiController, Route("api/tenants/{tenantId:guid}/support-inbox")]
[Authorize(Policy = AuthorizationPolicies.TenantScopedOperator)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AssociationSupportInboxController(MediatR.IMediator service) : ControllerBase
{
    [HttpGet]
    public Task<BizConnect.PlatformTenant.Application.Features.AssociationRegistrations.PagedResponse<BizConnect.PlatformTenant.Application.Features.PagedLists.SupportRequestListItemResponse>> List(Guid tenantId, CancellationToken ct, int page = 1, int pageSize = 20) => service.Send(new BizConnect.PlatformTenant.Application.Features.AssociationSupport.Queries.AssociationSupportList.AssociationSupportListQuery(tenantId, page, pageSize), ct);
    [HttpGet("{requestId:guid}")]
    public Task<SupportRequestResponse> Get(Guid tenantId, Guid requestId, CancellationToken ct) => service.Send(new BizConnect.PlatformTenant.Application.Features.AssociationSupport.Queries.AssociationSupportGet.AssociationSupportGetQuery(tenantId, requestId), ct);
    [HttpGet("{requestId:guid}/messages")]
    public Task<SupportMessagePage> Messages(Guid tenantId, Guid requestId, CancellationToken ct, int page = 1, int pageSize = 20) => service.Send(new BizConnect.PlatformTenant.Application.Features.AssociationSupport.Queries.AssociationSupportMessages.AssociationSupportMessagesQuery(tenantId, requestId, page, pageSize), ct);
    [HttpPost("{requestId:guid}/messages")]
    public Task<SupportRequestResponse> Reply(Guid tenantId, Guid requestId, SupportReplyInput input, CancellationToken ct) => service.Send(new BizConnect.PlatformTenant.Application.Features.AssociationSupport.Commands.AssociationSupportApply.AssociationSupportApplyCommand(tenantId, requestId, "REPLY", input), ct);
    [HttpPost("{requestId:guid}/resolve")]
    public Task<SupportRequestResponse> Resolve(Guid tenantId, Guid requestId, SupportReplyInput input, CancellationToken ct) => service.Send(new BizConnect.PlatformTenant.Application.Features.AssociationSupport.Commands.AssociationSupportApply.AssociationSupportApplyCommand(tenantId, requestId, "RESOLVE", input), ct);
    [HttpPost("{requestId:guid}/attachments"), RequestSizeLimit(2200000)]
    public async Task<SupportAttachmentView> Upload(Guid tenantId, Guid requestId, IFormFile file, CancellationToken ct)
    {
        if (file.Length > 2097152)
            throw new BizConnect.PlatformTenant.Application.Common.ApplicationValidationException("Image must be at most 2 MB.");
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream, ct);
        return await service.Send(new BizConnect.PlatformTenant.Application.Features.AssociationSupport.Commands.AssociationSupportUpload.AssociationSupportUploadCommand(tenantId, requestId, file.FileName, file.ContentType, stream.ToArray()), ct);
    }

    [HttpGet("{requestId:guid}/attachments/{attachmentId:guid}/download")]
    public async Task<IActionResult> Download(Guid tenantId, Guid requestId, Guid attachmentId, CancellationToken ct)
    {
        var file = await service.Send(new BizConnect.PlatformTenant.Application.Features.AssociationSupport.Queries.AssociationSupportDownload.AssociationSupportDownloadQuery(tenantId, requestId, attachmentId), ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(file.Content, file.ContentType, file.FileName);
    }
}
