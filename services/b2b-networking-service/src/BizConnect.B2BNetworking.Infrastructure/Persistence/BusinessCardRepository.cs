using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.BusinessCards;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

public sealed class BusinessCardRepository(B2BNetworkingDbContext db) : IBusinessCardRepository
{
    public Task<CompanySearchProjection?> CompanyAsync(Guid company, CancellationToken ct) =>
        db.Companies.AsNoTracking().SingleOrDefaultAsync(x => x.CompanyId == company, ct);
    public Task<BusinessCard?> OwnAsync(Guid company, Guid account, Guid id, CancellationToken ct) =>
        db.BusinessCards.SingleOrDefaultAsync(x => x.CompanyId == company && x.OwnerAccountId == account && x.BusinessCardId == id, ct);
    public Task<BusinessCard?> ByHashAsync(byte[] hash, CancellationToken ct) =>
        db.BusinessCards.AsNoTracking().SingleOrDefaultAsync(x => x.QrTokenHash == hash, ct);
    public async Task<bool> SharedMembershipAsync(Guid tenant, Guid scannerCompany, Guid cardCompany, CancellationToken ct) =>
        await db.Companies.AsNoTracking().AnyAsync(x => x.CompanyId == scannerCompany && x.Status == "ACTIVE", ct) &&
        await db.Memberships.AsNoTracking().AnyAsync(x => x.TenantId == tenant && x.CompanyId == scannerCompany && x.Status == "ACTIVE", ct) &&
        await db.Memberships.AsNoTracking().AnyAsync(x => x.TenantId == tenant && x.CompanyId == cardCompany && x.Status == "ACTIVE", ct);
    public void Add(BusinessCard card) => db.BusinessCards.Add(card);
    public async Task<PagedResult<BusinessCardView>> OwnListAsync(Guid company, Guid account, int page, int size, CancellationToken ct)
    {
        var query = db.BusinessCards.AsNoTracking().Where(x => x.CompanyId == company && x.OwnerAccountId == account);
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.IssuedAt).ThenBy(x => x.BusinessCardId).Skip(new Pagination(page, size).Offset).Take(size)
            .Select(x => new BusinessCardView(x.BusinessCardId, x.CompanyId, x.DisplayName, x.PositionTitle, x.Status, x.IssuedAt, x.ExpiresAt)).ToListAsync(ct);
        return new(rows, page, size, total);
    }
}

