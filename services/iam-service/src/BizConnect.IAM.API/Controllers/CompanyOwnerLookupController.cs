using BizConnect.IAM.Application.Features.CompanyOwners;
using BizConnect.IAM.Application.Features.CompanyOwners.Queries.CompanyOwnerLookup;
using BizConnect.IAM.API.Extensions;
using BizConnect.IAM.Application.Common;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.IAM.API.Controllers;
[ApiController, Route("api/internal/company/owner-lookup"), ApiExplorerSettings(IgnoreApi = true), RequestSizeLimit(16384)]
[Authorize(AuthenticationSchemes = CompanyServiceAuthentication.SchemeName)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyOwnerLookupController(IMediator mediator) : ControllerBase
{
    [HttpPost]
    public Task<IReadOnlyList<CompanyOwnerRecipient>> Lookup(CompanyOwnerLookupInput input, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirst("tenant_id")?.Value, out var tenant) || tenant != input.TenantId)
            throw new IamException("SERVICE_TENANT_SCOPE_MISMATCH", ErrorKind.Forbidden);
        return mediator.Send(new CompanyOwnerLookupQuery(input), ct);
    }
}
