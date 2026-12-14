using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;

public sealed class ProjectionStore(B2BNetworkingDbContext db, IClock clock) : IProjectionStore
{
    public async Task UpsertAsync(CompanySearchProjection projection, CancellationToken cancellationToken)
    {
        var stored = await db.Companies.FindAsync([projection.CompanyId], cancellationToken);
        if (stored is null) db.Companies.Add(projection);
        else stored.Apply(projection);
    }
    public async Task UpsertAsync(CompanyMembershipProjection projection, CancellationToken cancellationToken, DateTimeOffset? lastCancelledAt = null)
    {
        var stored = await db.Memberships.FindAsync([projection.MembershipId], cancellationToken);
        if (stored is null) db.Memberships.Add(projection);
        else if (!stored.Apply(projection) && stored.SourceVersion != projection.SourceVersion) return;
        // A refresh may observe a rejoined member without ever receiving the intervening cancellation.
        if (projection.Status == "CANCELLED" || lastCancelledAt.HasValue)
            await DepartedMembershipPosts.RemoveAsync(db, projection.CompanyId, projection.TenantId, clock.UtcNow,
                cancellationToken, projection.Status == "CANCELLED" ? null : lastCancelledAt);
    }
    public async Task ReplaceIndustriesAsync(Guid companyId, IReadOnlyList<CompanyIndustryProjection> industries,
        CancellationToken cancellationToken)
    {
        db.Industries.RemoveRange(await db.Industries.Where(x => x.CompanyId == companyId).ToListAsync(cancellationToken));
        await db.SaveChangesAsync(cancellationToken);
        db.Industries.AddRange(industries);
    }
}

