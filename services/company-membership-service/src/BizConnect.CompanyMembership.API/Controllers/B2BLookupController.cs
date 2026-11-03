using BizConnect.CompanyMembership.API.Security;
using BizConnect.CompanyMembership.Application.Features.B2B;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using BizConnect.CompanyMembership.Application.Features.B2B.Queries.GetB2BCompanyPage;
using BizConnect.CompanyMembership.Application.Features.B2B.Queries.GetB2BCompanySnapshot;
namespace BizConnect.CompanyMembership.API.Controllers;
[ApiController, Route("api/internal/b2b/companies")]
[Authorize(AuthenticationSchemes = B2BLookupAuthentication.SchemeName)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class B2BLookupController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<B2BCompanySnapshot>> Page(CancellationToken ct, Guid? after = null, int size = 100) => mediator.Send(new GetB2BCompanyPageQuery(after, size), ct);
    [HttpGet("{companyId:guid}")]
    public Task<B2BCompanySnapshot> Snapshot(Guid companyId, CancellationToken ct) => mediator.Send(new GetB2BCompanySnapshotQuery(companyId), ct);
}
