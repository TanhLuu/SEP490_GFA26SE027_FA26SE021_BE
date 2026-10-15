using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SavePackage;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SetPackageActive;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetPackage;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.ListPackages;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.CompanyMembership.API.Controllers;

[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/membership-packages"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipPackagesController(IMediator mediator) : ControllerBase
{
    [HttpGet] public Task<MembershipPage<MembershipPackage>> List(Guid tenantId, CancellationToken ct, [FromQuery] ActiveStatus? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => mediator.Send(new ListPackagesQuery(tenantId, status, page, pageSize), ct);
    [HttpGet("{packageId:guid}")] public Task<MembershipPackage> Get(Guid tenantId, Guid packageId, CancellationToken ct) => mediator.Send(new GetPackageQuery(tenantId, packageId), ct);
    [HttpPost] public async Task<ActionResult<MembershipPackage>> Create(Guid tenantId, PackageInput input, CancellationToken ct)
    { var package = await mediator.Send(new SavePackageCommand(tenantId, null, input), ct); return CreatedAtAction(nameof(Get), new { tenantId, packageId = package.PackageId }, package); }
    [HttpPut("{packageId:guid}")] public Task<MembershipPackage> Update(Guid tenantId, Guid packageId, PackageInput input, CancellationToken ct) => mediator.Send(new SavePackageCommand(tenantId, packageId, input), ct);
    [HttpPost("{packageId:guid}/activate")] public Task<MembershipPackage> Activate(Guid tenantId, Guid packageId, CancellationToken ct) => mediator.Send(new SetPackageActiveCommand(tenantId, packageId, true), ct);
    [HttpPost("{packageId:guid}/deactivate")] public Task<MembershipPackage> Deactivate(Guid tenantId, Guid packageId, CancellationToken ct) => mediator.Send(new SetPackageActiveCommand(tenantId, packageId, false), ct);

}
