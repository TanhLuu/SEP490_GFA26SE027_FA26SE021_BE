using System.ComponentModel.DataAnnotations;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.BusinessCards;
using BizConnect.B2BNetworking.Application.Networking;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.B2BNetworking.API.Controllers;

public sealed record IssueBusinessCardInput([Required, MaxLength(150)] string DisplayName, [MaxLength(150)] string? PositionTitle = null, DateTimeOffset? ExpiresAt = null);
public sealed record ResolveBusinessCardInput([Required] string QrToken);
public sealed record RequestBusinessCardConnectionInput([Required] string QrToken, Guid TenantId, string? Reason = null);
[ApiController, Authorize, Route("api/companies/{companyId:guid}/b2b/business-cards")]
public sealed class BusinessCardsController(ISender sender) : ControllerBase
{
    [HttpPost("personal")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<PersonalBusinessCardView> Personal(Guid companyId, CancellationToken ct) =>
        sender.Send(new EnsurePersonalBusinessCardCommand(companyId), ct);
    [HttpPost("personal/rotate")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<PersonalBusinessCardView> RotatePersonal(Guid companyId, CancellationToken ct) =>
        sender.Send(new EnsurePersonalBusinessCardCommand(companyId, true), ct);
    [HttpPost]
    public async Task<ActionResult<IssuedBusinessCardView>> Issue(Guid companyId, IssueBusinessCardInput input, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await sender.Send(new IssueBusinessCardCommand(companyId, input.DisplayName, input.PositionTitle, input.ExpiresAt), ct));
    [HttpGet]
    public Task<PagedResult<BusinessCardView>> Mine(Guid companyId, int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        sender.Send(new GetMyBusinessCardsQuery(companyId, page, pageSize), ct);
    [HttpPost("{cardId:guid}/revoke")]
    public Task<BusinessCardView> Revoke(Guid companyId, Guid cardId, CancellationToken ct) => sender.Send(new RevokeBusinessCardCommand(companyId, cardId), ct);
    [HttpPost("connection-requests")]
    public Task<ConnectionView> CreateRequest(Guid companyId, RequestBusinessCardConnectionInput input, CancellationToken ct) =>
        sender.Send(new RequestConnectionFromBusinessCardCommand(companyId, input.QrToken, input.TenantId, input.Reason), ct);
}
[ApiController, Route("api/b2b/business-cards")]
public sealed class BusinessCardQrController(ISender sender) : ControllerBase
{
    // Token in POST body, never URL/query string. Query remains read-only.
    [AllowAnonymous, HttpPost("resolve")]
    public Task<BusinessCardQrView> Resolve(ResolveBusinessCardInput input, CancellationToken ct) =>
        sender.Send(new ResolveBusinessCardQrQuery(input.QrToken), ct);
}
