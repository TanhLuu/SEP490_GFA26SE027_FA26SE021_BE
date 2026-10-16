using BizConnect.IAM.API.Extensions;
using BizConnect.IAM.Infrastructure.Persistence;
using BizConnect.IAM.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.IAM.API.Controllers;
[ApiController, Route("api/internal/company/association-admins"), ApiExplorerSettings(IgnoreApi = true), RequestSizeLimit(16384)]
[Authorize(AuthenticationSchemes = CompanyServiceAuthentication.SchemeName)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyAssociationAdminsController(IAMDbContext db, TimeProvider clock) : ControllerBase
{
    public sealed record Input(Guid TenantId);
    [HttpPost]
    public async Task<IActionResult> Lookup(Input input, CancellationToken ct)
    {
        if (input.TenantId == Guid.Empty || !Guid.TryParse(User.FindFirst("tenant_id")?.Value, out var tenant) || tenant != input.TenantId)
            return Forbid(CompanyServiceAuthentication.SchemeName);
        var now = clock.GetUtcNow();
        var ids = await (from assignment in db.AccountRoleAssignments.AsNoTracking()
            join role in db.Roles.AsNoTracking() on assignment.RoleId equals role.RoleId
            join account in db.Accounts.AsNoTracking() on assignment.AccountId equals account.AccountId
            where assignment.Status == RoleAssignmentStatus.ACTIVE && assignment.RevokedAt == null
                && assignment.TargetScopeType == ScopeType.TENANT && assignment.TargetScopeId == input.TenantId
                && assignment.EffectiveFrom <= now && (assignment.ExpiresAt == null || assignment.ExpiresAt > now)
                && role.RoleType == RoleType.SYSTEM && role.Status == RoleStatus.ACTIVE && role.Code == "ASSOCIATION_ADMIN"
                && role.OwnerScopeType == OwnerScopeType.PLATFORM && role.OwnerScopeId == null && account.Status == AccountStatus.ACTIVE
            select account.AccountId).Distinct().OrderBy(x => x).Take(1000).ToArrayAsync(ct);
        return Ok(new { accountIds = ids });
    }
}
