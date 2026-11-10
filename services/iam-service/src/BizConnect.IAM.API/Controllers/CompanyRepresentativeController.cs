using BizConnect.IAM.Application.Features.CompanyOwners;
using BizConnect.IAM.Application.Features.CompanyOwners.Queries.CompanyRepresentative;
using BizConnect.IAM.API.Extensions;
using BizConnect.IAM.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MediatR;

namespace BizConnect.IAM.API.Controllers;

[ApiController, Route("api/internal/company/{companyId:guid}/representative"), ApiExplorerSettings(IgnoreApi = true)]
[Authorize(AuthenticationSchemes = CompanyServiceAuthentication.SchemeName)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyRepresentativeController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<CompanyRepresentativeName> Representative(Guid companyId, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirst("company_id")?.Value, out var company) || company != companyId)
            throw new IamException("SERVICE_COMPANY_SCOPE_MISMATCH", ErrorKind.Forbidden);
        return mediator.Send(new CompanyRepresentativeQuery(companyId), ct);
    }
}
