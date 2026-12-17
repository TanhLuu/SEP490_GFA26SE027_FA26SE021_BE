using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SavePackage;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SetPackageActive;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetPackage;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.ListPackages;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
namespace BizConnect.CompanyMembership.API.Controllers;
[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/membership-packages"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipPackagesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<MembershipPage<MembershipPackageView>> List(Guid tenantId, CancellationToken ct, [FromQuery] ActiveStatus? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] string? search = null, [FromQuery] string? billingCycle = null) => mediator.Send(new ListPackagesQuery(tenantId, status, page, pageSize, search, billingCycle), ct);
    [HttpGet("{packageId:guid}")]
    public Task<MembershipPackageView> Get(Guid tenantId, Guid packageId, CancellationToken ct) => mediator.Send(new GetPackageQuery(tenantId, packageId), ct);
    [HttpPost]
    public async Task<ActionResult<MembershipPackageView>> Create(Guid tenantId, PackageInput input, CancellationToken ct)
    {
        var package = await mediator.Send(new SavePackageCommand(tenantId, null, input), ct);
        return CreatedAtAction(nameof(Get), new { tenantId, packageId = package.PackageId }, package);
    }

    [HttpPut("{packageId:guid}")]
    public Task<MembershipPackageView> Update(Guid tenantId, Guid packageId, PackageInput input, CancellationToken ct) => mediator.Send(new SavePackageCommand(tenantId, packageId, input), ct);
    [HttpPost("{packageId:guid}/activate")]
    public Task<MembershipPackageView> Activate(Guid tenantId, Guid packageId, CancellationToken ct) => mediator.Send(new SetPackageActiveCommand(tenantId, packageId, true), ct);
    [HttpPost("{packageId:guid}/deactivate")]
    public Task<MembershipPackageView> Deactivate(Guid tenantId, Guid packageId, CancellationToken ct) => mediator.Send(new SetPackageActiveCommand(tenantId, packageId, false), ct);
}
