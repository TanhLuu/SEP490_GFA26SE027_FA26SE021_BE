using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController, Authorize, Route("api/associations/{tenantId:guid}/availability")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AssociationAvailabilityController(PlatformTenantDbContext db, ICurrentAccount current) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(Guid tenantId, CancellationToken ct)
    {
        var tenant = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId, ct);
        if (tenant is null) return NotFound();
        var change = await db.TenantStatusHistory.AsNoTracking().Where(x => x.TenantId == tenantId && x.ToStatus == tenant.Status)
            .OrderByDescending(x => x.ChangedAt).ThenByDescending(x => x.HistoryId).FirstOrDefaultAsync(ct);
        // Only the association's verified staff/administrator and SA may see an administrative reason.
        var reason = current.IsSuperAdmin || current.TenantId == tenantId ? change?.Reason : null;
        return Ok(new { TenantId = tenantId, Status = tenant.Status.ToString(), Reason = reason,
            ChangedAt = change?.ChangedAt, tenant.Version });
    }
}
