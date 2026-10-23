using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CompanyMembership.API.Controllers;

[ApiController, Route("api/internal/tenant-usage/{tenantId:guid}")]
[Authorize(AuthenticationSchemes = PlatformStorageAuthentication.SchemeName)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InternalTenantUsageController(ICompanyStore store, TimeProvider clock) : ControllerBase
{
    [HttpGet]
    public async Task<object> Read(Guid tenantId, CancellationToken ct)
    {
        Rules.Require(User.FindFirst("platform.tenant")?.Value == tenantId.ToString("D"), 403, "TENANT_SCOPE_MISMATCH");
        var now = clock.GetUtcNow();
        var (start, end) = BizConnect.Time.VietnamTime.Month(now);
        var active = await store.CountAsync<Membership>(x => x.TenantId == tenantId && x.Status == MembershipStatus.ACTIVE, ct);
        var reserved = await store.CountAsync<Membership>(x => x.TenantId == tenantId && x.Status == MembershipStatus.PENDING_FEE, ct);
        var questions = await MonthlyQuestionUsage.ReadAsync(store,tenantId,null,start,end,ct);
        return new { TenantId = tenantId, ActiveMembers = active, ReservedMembers = reserved,
            ChatQuestionsUsed = questions, PeriodStart = start, PeriodEnd = end, ObservedAt = now };
    }
}
