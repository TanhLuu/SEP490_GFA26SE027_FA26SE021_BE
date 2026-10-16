using BizConnect.IAM.API.Extensions;
using BizConnect.IAM.Infrastructure.Persistence;
using BizConnect.IAM.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.IAM.API.Controllers;

// Machine-only account IDs. No emails, credentials or cross-tenant profiles are exposed.
[ApiController, Route("api/internal/platform-tenant/support-recipients")]
[Authorize(AuthenticationSchemes = PlatformServiceAuthentication.SchemeName)]
public sealed class PlatformSupportRecipientsController(IAMDbContext db, TimeProvider clock) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(string side, CancellationToken ct, Guid? tenantId = null, Guid? companyId = null)
    {
        // A company request only ever notifies the platform side; its token is bound to that company.
        var subject = tenantId ?? companyId;
        if (subject is null || subject == Guid.Empty || tenantId is not null && companyId is not null
            || User.FindFirst("tenant_id")?.Value != subject.Value.ToString("D") || side is not ("AA" or "SA") || side == "AA" && tenantId is null)
            return Forbid(PlatformServiceAuthentication.SchemeName);
        var now = clock.GetUtcNow();
        var roleCode = side == "SA" ? "SUPER_ADMIN" : "ASSOCIATION_ADMIN";
        var scope = side == "SA" ? ScopeType.PLATFORM : ScopeType.TENANT;
        var ids = await (from assignment in db.AccountRoleAssignments.AsNoTracking()
            join role in db.Roles.AsNoTracking() on assignment.RoleId equals role.RoleId
            join account in db.Accounts.AsNoTracking() on assignment.AccountId equals account.AccountId
            where assignment.Status == RoleAssignmentStatus.ACTIVE && assignment.RevokedAt == null
                && assignment.TargetScopeType == scope && (side == "SA" ? assignment.TargetScopeId == null : assignment.TargetScopeId == tenantId)
                && assignment.EffectiveFrom <= now && (assignment.ExpiresAt == null || assignment.ExpiresAt > now)
                && role.RoleType == RoleType.SYSTEM && role.Status == RoleStatus.ACTIVE && role.Code == roleCode
                && role.OwnerScopeType == OwnerScopeType.PLATFORM && role.OwnerScopeId == null && account.Status == AccountStatus.ACTIVE
            select account.AccountId).Distinct().OrderBy(x => x).Take(1000).ToArrayAsync(ct);
        return Ok(new { accountIds = ids });
    }
}
