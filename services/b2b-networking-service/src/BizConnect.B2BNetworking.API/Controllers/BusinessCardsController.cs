using BizConnect.B2BNetworking.Application.Features.BusinessCards.Commands.RequestConnectionFromBusinessCard;
using BizConnect.B2BNetworking.Application.Features.BusinessCards.Queries.GetPersonalBusinessCard;
using BizConnect.B2BNetworking.Application.Features.BusinessCards.Queries.ResolveBusinessCardQr;
using System.ComponentModel.DataAnnotations;
using BizConnect.B2BNetworking.Application.Features.BusinessCards;
using BizConnect.B2BNetworking.Application.Features.Networking;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.B2BNetworking.API.Controllers;

public sealed record ResolveBusinessCardInput([Required, MaxLength(80)] string QrData);
public sealed record RequestBusinessCardConnectionInput([Required, MaxLength(80)] string QrData, Guid TenantId, string? Reason = null);
[ApiController, Authorize, Route("api/companies/{companyId:guid}/b2b/business-cards")]
public sealed class BusinessCardsController(ISender sender) : ControllerBase
{
    [HttpGet("personal"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<PersonalBusinessCardView> Personal(Guid companyId, CancellationToken ct) => sender.Send(new GetPersonalBusinessCardQuery(companyId), ct);
    [HttpPost("connection-requests")]
    public Task<ConnectionView> CreateRequest(Guid companyId, RequestBusinessCardConnectionInput input, CancellationToken ct) =>
        sender.Send(new RequestConnectionFromBusinessCardCommand(companyId, input.QrData, input.TenantId, input.Reason), ct);
}
[ApiController, Route("api/b2b/business-cards")]
public sealed class BusinessCardQrController(ISender sender) : ControllerBase
{
    [AllowAnonymous, HttpPost("resolve"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<BusinessCardDetails> Resolve(ResolveBusinessCardInput input, CancellationToken ct) => sender.Send(new ResolveBusinessCardQrQuery(input.QrData), ct);
}
