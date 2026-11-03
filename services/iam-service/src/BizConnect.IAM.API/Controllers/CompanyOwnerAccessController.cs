using BizConnect.IAM.Application.Features.CompanyOwners;
using BizConnect.IAM.Application.Features.CompanyOwners.Queries.CompanyRepresentative;
using BizConnect.IAM.API.Extensions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization.Commands.CompanyOwnerAccess;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MediatR;

namespace BizConnect.IAM.API.Controllers;

[ApiController, Route("api/internal/company/owner-access"), RequestSizeLimit(8192)]
[Authorize(AuthenticationSchemes = CompanyServiceAuthentication.SchemeName)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyOwnerAccessController(IMediator mediator) : ControllerBase
{
    [HttpPost]
    public Task<CompanyOwnerAccessResult> Execute(CompanyOwnerAccessCommand command, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirst("company_id")?.Value, out var company) || company != command.CompanyId)
            throw new IamException("SERVICE_COMPANY_SCOPE_MISMATCH", ErrorKind.Forbidden);
        return mediator.Send(command, ct);
    }
    [HttpGet("/api/internal/company/{companyId:guid}/representative"), ApiExplorerSettings(IgnoreApi = true)]
    public Task<CompanyRepresentativeName> Representative(Guid companyId, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirst("company_id")?.Value, out var company) || company != companyId)
            throw new IamException("SERVICE_COMPANY_SCOPE_MISMATCH", ErrorKind.Forbidden);
        return mediator.Send(new CompanyRepresentativeQuery(companyId), ct);
    }
}
