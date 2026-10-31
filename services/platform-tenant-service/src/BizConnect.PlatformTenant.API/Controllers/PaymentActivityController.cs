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
        if (tenant is null) return NotFound();
        // A pending association pays its first plan only after the legal dossier is approved; any other value is "on hold".
        var status = tenant.Status == BizConnect.PlatformTenant.Domain.Enums.TenantStatus.PENDING
            && !await BizConnect.PlatformTenant.Infrastructure.Identity.AssociationLegalRules.ApprovedAsync(db, id, ct)
            ? "VERIFICATION_REQUIRED" : tenant.Status.ToString();
        return Ok(new { ResourceId = id, Status = status, tenant.Version });
    }
}
