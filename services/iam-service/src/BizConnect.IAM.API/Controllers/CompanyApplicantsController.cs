using BizConnect.IAM.API.Extensions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.CompanyOwners;
using BizConnect.IAM.Application.Features.CompanyOwners.Queries.CompanyApplicant;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.IAM.API.Controllers;

/// <summary>Where Company/Membership writes about a registration result, before the applicant holds any role.</summary>
[ApiController, Route("api/internal/company/applicants/{accountId:guid}"), ApiExplorerSettings(IgnoreApi = true)]
[Authorize(AuthenticationSchemes = CompanyServiceAuthentication.SchemeName)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyApplicantsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<CompanyApplicantContact> Contact(Guid accountId, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirst("account_id")?.Value, out var account) || account != accountId)
            throw new IamException("SERVICE_ACCOUNT_SCOPE_MISMATCH", ErrorKind.Forbidden);
        return mediator.Send(new CompanyApplicantQuery(accountId), ct);
    }
}
