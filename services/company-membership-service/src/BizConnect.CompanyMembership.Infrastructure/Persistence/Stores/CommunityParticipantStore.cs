using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

using BizConnect.CompanyMembership.Application.Features.Community;
namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;
public sealed class CommunityParticipantStore(CompanyMembershipDbContext db) : ICommunityParticipantDirectory
{
    public async Task<IReadOnlyList<ParticipantCompany>> ReadAsync(Guid tenant, ParticipantDirectoryRequest request, CancellationToken ct)
    {
        var members = request.MembershipIds?.Distinct().ToArray() ?? [];
        var companies = request.CompanyIds?.Distinct().ToArray() ?? [];
        return await (
            from c in db.Companies.AsNoTracking()join m in db.Memberships.Where(m => m.TenantId == tenant)on c.CompanyId equals m.CompanyId into membership
            from m in membership.DefaultIfEmpty()
            where companies.Contains(c.CompanyId) || m != null && members.Contains(m.MembershipId)select new ParticipantCompany(m == null ? null : m.MembershipId, c.CompanyId, c.DisplayName == "" ? c.LegalName : c.DisplayName)).ToArrayAsync(ct);
    }
}
