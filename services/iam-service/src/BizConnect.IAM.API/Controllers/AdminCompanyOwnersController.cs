using BizConnect.IAM.Application.Features.Administration.Queries.ListCompanyOwners;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.IAM.API.Controllers;

[ApiController, Authorize, Route("api/admin/companies/{companyId:guid}/owners")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminCompanyOwnersController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<CompanyOwnerContact>> List(Guid companyId, CancellationToken ct)
        => mediator.Send(new ListCompanyOwnersQuery(companyId), ct);
}
