using BizConnect.CompanyMembership.API.Security;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CompanyMembership.API.Controllers;

[ApiController, Authorize(AuthenticationSchemes = BillingActivityAuthentication.SchemeName)]
[Route("api/internal/payments/companies/{id:guid}/activity")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PaymentActivityController(ICompanyStore store) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var company = await store.FindAsync<Company>(x => x.CompanyId == id, ct);
        return company is null ? NotFound() : Ok(new { ResourceId = id, Status = company.Status.ToString(), company.Version });
    }
}
