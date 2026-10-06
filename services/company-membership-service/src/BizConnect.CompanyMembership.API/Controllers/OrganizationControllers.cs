using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Application.Features.MemberOffers.Commands.ChangeMemberOfferStatus;
using BizConnect.CompanyMembership.Application.Features.MemberOffers.Commands.SaveMemberOffer;
using BizConnect.CompanyMembership.Application.Features.MemberOffers.Queries.GetCompanyMemberOffer;
using BizConnect.CompanyMembership.Application.Features.MemberOffers.Queries.ListCompanyMemberOffers;
using BizConnect.CompanyMembership.Application.Features.MemberOffers.Queries.ListTenantMemberOffers;
using BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Commands.ChangeUnitStatus;
using BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Commands.SaveUnit;
using BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Commands.SaveUnitType;
using BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Commands.SetUnitParticipation;
using BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Commands.SetUnitTypeActive;
using BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Queries.GetUnit;
using BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Queries.GetUnitType;
using BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Queries.ListUnitParticipants;
using BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Queries.ListUnits;
using BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Queries.ListUnitTypes;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CompanyMembership.API.Controllers;

[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/unit-types"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OrganizationUnitTypesController(IMediator mediator) : ControllerBase
{
    [HttpGet] public Task<MembershipPage<OrganizationUnitType>> List(Guid tenantId, CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => mediator.Send(new ListUnitTypesQuery(tenantId, page, pageSize), ct);
    [HttpGet("{id:guid}")] public Task<OrganizationUnitType> Get(Guid tenantId, Guid id, CancellationToken ct) => mediator.Send(new GetUnitTypeQuery(tenantId, id), ct);
    [HttpPost] public async Task<ActionResult<OrganizationUnitType>> Create(Guid tenantId, UnitTypeInput input, CancellationToken ct)
    { var row = await mediator.Send(new SaveUnitTypeCommand(tenantId, null, input), ct); return CreatedAtAction(nameof(Get), new { tenantId, id = row.UnitTypeId }, row); }
    [HttpPut("{id:guid}")] public Task<OrganizationUnitType> Update(Guid tenantId, Guid id, UnitTypeInput input, CancellationToken ct) => mediator.Send(new SaveUnitTypeCommand(tenantId, id, input), ct);
    [HttpPost("{id:guid}/activate")] public Task<OrganizationUnitType> Activate(Guid tenantId, Guid id, CancellationToken ct) => mediator.Send(new SetUnitTypeActiveCommand(tenantId, id, true), ct);
    [HttpPost("{id:guid}/deactivate")] public Task<OrganizationUnitType> Deactivate(Guid tenantId, Guid id, CancellationToken ct) => mediator.Send(new SetUnitTypeActiveCommand(tenantId, id, false), ct);
}
[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/units"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OrganizationUnitsController(IMediator mediator) : ControllerBase
{
    [HttpGet] public Task<MembershipPage<OrganizationUnit>> List(Guid tenantId, CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => mediator.Send(new ListUnitsQuery(tenantId, page, pageSize), ct);
    [HttpGet("{id:guid}")] public Task<OrganizationUnit> Get(Guid tenantId, Guid id, CancellationToken ct) => mediator.Send(new GetUnitQuery(tenantId, id), ct);
    [HttpPost] public async Task<ActionResult<OrganizationUnit>> Create(Guid tenantId, OrganizationUnitInput input, CancellationToken ct)
    { var row = await mediator.Send(new SaveUnitCommand(tenantId, null, input), ct); return CreatedAtAction(nameof(Get), new { tenantId, id = row.OrganizationUnitId }, row); }
    [HttpPut("{id:guid}")] public Task<OrganizationUnit> Update(Guid tenantId, Guid id, OrganizationUnitInput input, CancellationToken ct) => mediator.Send(new SaveUnitCommand(tenantId, id, input), ct);
    [HttpPost("{id:guid}/activate")] public Task<OrganizationUnit> Activate(Guid tenantId, Guid id, CancellationToken ct) => mediator.Send(new ChangeUnitStatusCommand(tenantId, id, OrganizationUnitStatus.ACTIVE), ct);
    [HttpPost("{id:guid}/deactivate")] public Task<OrganizationUnit> Deactivate(Guid tenantId, Guid id, CancellationToken ct) => mediator.Send(new ChangeUnitStatusCommand(tenantId, id, OrganizationUnitStatus.INACTIVE), ct);
    [HttpPost("{id:guid}/archive")] public Task<OrganizationUnit> Archive(Guid tenantId, Guid id, CancellationToken ct) => mediator.Send(new ChangeUnitStatusCommand(tenantId, id, OrganizationUnitStatus.ARCHIVED), ct);
    [HttpGet("{id:guid}/memberships")] public Task<MembershipPage<UnitParticipation>> Members(Guid tenantId, Guid id, CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => mediator.Send(new ListUnitParticipantsQuery(tenantId, id, page, pageSize), ct);
    [HttpPost("{id:guid}/memberships/{membershipId:guid}/join")] public Task<OrganizationUnitMembership> Join(Guid tenantId, Guid id, Guid membershipId, VersionCommand input, CancellationToken ct) => mediator.Send(new SetUnitParticipationCommand(tenantId, id, membershipId, true, input), ct);
    [HttpPost("{id:guid}/memberships/{membershipId:guid}/leave")] public Task<OrganizationUnitMembership> Leave(Guid tenantId, Guid id, Guid membershipId, VersionCommand input, CancellationToken ct) => mediator.Send(new SetUnitParticipationCommand(tenantId, id, membershipId, false, input), ct);
}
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
