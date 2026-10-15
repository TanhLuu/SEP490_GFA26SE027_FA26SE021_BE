using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Application.Features.MemberOffers.Commands.ChangeMemberOfferStatus;
using BizConnect.CompanyMembership.Application.Features.MemberOffers.Commands.SaveMemberOffer;
using BizConnect.CompanyMembership.Application.Features.MemberOffers.Queries.GetCompanyMemberOffer;
using BizConnect.CompanyMembership.Application.Features.MemberOffers.Queries.ListCompanyMemberOffers;
using BizConnect.CompanyMembership.Application.Features.MemberOffers.Queries.ListTenantMemberOffers;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CompanyMembership.API.Controllers;

[ApiController, Authorize, Route("api/companies/{companyId:guid}/memberships/{membershipId:guid}/offers"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MemberOffersController(IMediator mediator) : ControllerBase
{
    [HttpGet] public Task<MembershipPage<MemberOfferView>> List(Guid companyId, Guid membershipId, CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => mediator.Send(new ListCompanyMemberOffersQuery(companyId, membershipId, page, pageSize), ct);
    [HttpGet("{id:guid}")] public Task<MemberOfferView> Get(Guid companyId, Guid membershipId, Guid id, CancellationToken ct) => mediator.Send(new GetCompanyMemberOfferQuery(companyId, membershipId, id), ct);
    [HttpPost] public async Task<ActionResult<MemberOffer>> Create(Guid companyId, Guid membershipId, MemberOfferInput input, CancellationToken ct)
    { var row = await mediator.Send(new SaveMemberOfferCommand(companyId, membershipId, null, input), ct); return CreatedAtAction(nameof(Get), new { companyId, membershipId, id = row.MemberOfferId }, row); }
    [HttpPut("{id:guid}")] public Task<MemberOffer> Update(Guid companyId, Guid membershipId, Guid id, MemberOfferInput input, CancellationToken ct) => mediator.Send(new SaveMemberOfferCommand(companyId, membershipId, id, input), ct);
    [HttpPost("{id:guid}/activate")] public Task<MemberOffer> Activate(Guid companyId, Guid membershipId, Guid id, VersionCommand input, CancellationToken ct) => mediator.Send(new ChangeMemberOfferStatusCommand(companyId, membershipId, id, MemberOfferStatus.ACTIVE, input), ct);
    [HttpPost("{id:guid}/expire")] public Task<MemberOffer> Expire(Guid companyId, Guid membershipId, Guid id, VersionCommand input, CancellationToken ct) => mediator.Send(new ChangeMemberOfferStatusCommand(companyId, membershipId, id, MemberOfferStatus.EXPIRED, input), ct);
    [HttpPost("{id:guid}/deactivate")] public Task<MemberOffer> Deactivate(Guid companyId, Guid membershipId, Guid id, VersionCommand input, CancellationToken ct) => mediator.Send(new ChangeMemberOfferStatusCommand(companyId, membershipId, id, MemberOfferStatus.ARCHIVED, input), ct);
}
[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/offers")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AssociationMemberOffersController(IMediator mediator) : ControllerBase
{
    [HttpGet] public Task<MembershipPage<MemberOfferView>> List(Guid tenantId, Guid membershipId, CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => mediator.Send(new ListTenantMemberOffersQuery(tenantId, membershipId, page, pageSize), ct);
}
