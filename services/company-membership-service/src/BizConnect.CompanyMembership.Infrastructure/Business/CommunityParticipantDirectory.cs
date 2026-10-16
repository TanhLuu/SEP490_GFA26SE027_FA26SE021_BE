using BizConnect.CompanyMembership.Application.Features.Community.Queries;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CompanyMembership.Infrastructure.Business;

public sealed class CommunityParticipantDirectory(CompanyMembershipDbContext db) : ICommunityParticipantDirectory
{
    public async Task<IReadOnlyList<ParticipantCompany>> ReadAsync(Guid tenant, ParticipantDirectoryRequest request, CancellationToken ct)
    {
        var members = request.MembershipIds?.Distinct().ToArray() ?? [];
        var companies = request.CompanyIds?.Distinct().ToArray() ?? [];
        Rules.Require(tenant != Guid.Empty && members.Length + companies.Length is > 0 and <= 100 &&
            !members.Contains(Guid.Empty) && !companies.Contains(Guid.Empty), 400, "INVALID_COMMUNITY_DIRECTORY_REQUEST");
        return await (from c in db.Companies.AsNoTracking()
                      join m in db.Memberships.Where(m => m.TenantId == tenant) on c.CompanyId equals m.CompanyId into membership
                      from m in membership.DefaultIfEmpty()
                      where companies.Contains(c.CompanyId) || m != null && members.Contains(m.MembershipId)
                      select new ParticipantCompany(m == null ? null : m.MembershipId, c.CompanyId,
                          c.DisplayName == "" ? c.LegalName : c.DisplayName)).ToArrayAsync(ct);
    }
}
