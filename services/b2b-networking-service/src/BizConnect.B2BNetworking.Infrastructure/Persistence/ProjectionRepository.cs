using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Domain;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

public sealed class ProjectionRepository(B2BNetworkingDbContext db) : IProjectionRepository
{
    public async Task UpsertAsync(CompanySearchProjection projection, CancellationToken cancellationToken)
    {
        var stored = await db.Companies.FindAsync([projection.CompanyId], cancellationToken);
        if (stored is null) db.Companies.Add(projection);
        else stored.Apply(projection);
    }
    public async Task UpsertAsync(CompanyCapabilityProjection projection, CancellationToken cancellationToken)
    {
        var stored = await db.Capabilities.FindAsync([projection.CapabilityId], cancellationToken);
        if (stored is null) db.Capabilities.Add(projection);
        else stored.Apply(projection);
    }
    public async Task UpsertAsync(CompanyMembershipProjection projection, CancellationToken cancellationToken)
    {
        var stored = await db.Memberships.FindAsync([projection.MembershipId], cancellationToken);
        if (stored is null) db.Memberships.Add(projection);
        else stored.Apply(projection);
    }
    public async Task ReplaceIndustriesAsync(Guid companyId, IReadOnlyList<CompanyIndustryProjection> industries,
        CancellationToken cancellationToken)
    {
        db.Industries.RemoveRange(await db.Industries.Where(x => x.CompanyId == companyId).ToListAsync(cancellationToken));
        await db.SaveChangesAsync(cancellationToken);
        db.Industries.AddRange(industries);
    }
}

