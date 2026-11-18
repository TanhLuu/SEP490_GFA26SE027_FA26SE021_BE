using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.AiAssistant;

public static class AssistantMemberAccess
{
    public static async Task RequireAsync(IBusinessActor actor, ICompanyDataStore store,
        Guid company, Guid tenant, DateTimeOffset now, CancellationToken ct)
    {
        Rules.Require(tenant != Guid.Empty && company != Guid.Empty, 400, "AI_INVALID_REQUEST");
        await actor.OwnerAsync(company, ct);
        Rules.Require(await store.FindAsync<Company>(x => x.CompanyId == company && x.Status == CompanyStatus.ACTIVE, ct) is not null, 403, "ACTIVE_COMPANY_REQUIRED");
        Rules.Require(await store.FindAsync<Membership>(x => x.CompanyId == company && x.TenantId == tenant && x.Status == MembershipStatus.ACTIVE && (x.StartsAt == null || x.StartsAt <= now) && (x.EndsAt == null || x.EndsAt > now), ct) is not null, 403, "ACTIVE_MEMBERSHIP_REQUIRED");
    }
}
