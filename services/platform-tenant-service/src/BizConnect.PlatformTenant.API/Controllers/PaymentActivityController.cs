using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController, Authorize(AuthenticationSchemes = BillingActivityAuthentication.SchemeName + "," + IamTenantActivityAuthentication.SchemeName)]
[Route("api/internal/payments/tenants/{id:guid}/activity")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PaymentActivityController(PlatformTenantDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var tenant = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == id, ct);
        return tenant is null ? NotFound() : Ok(new { ResourceId = id, Status = tenant.Status.ToString(), tenant.Version });
    }
}
