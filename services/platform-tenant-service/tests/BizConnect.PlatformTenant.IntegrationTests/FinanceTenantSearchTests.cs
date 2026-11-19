using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class FinanceTenantSearchTests(PlatformDatabase fixture) : IClassFixture<PlatformDatabase>
{
    [Fact]
    public async Task SearchFoldsVietnameseAndTreatsPercentAndUnderscoreLiterally()
    {
        await using var db = fixture.Open();
        var first = new Tenant { TenantId = Guid.NewGuid(), TenantCode = "FIX-" + Guid.NewGuid().ToString("N"), LegalName = "Hiệp hội Đà Nẵng 100%_", Status = TenantStatus.ACTIVE, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow };
        var other = new Tenant { TenantId = Guid.NewGuid(), TenantCode = "FIX-" + Guid.NewGuid().ToString("N"), LegalName = "Hiệp hội Đà Nẵng 100ABC", Status = TenantStatus.ACTIVE, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow };
        db.AddRange(first, other);
        await db.SaveChangesAsync();
        var store = new TenantStore(db);
        Assert.Equal(2, (await store.SearchIdsAsync("DA NANG", default)).Count);
        Assert.Equal(2, (await store.SearchIdsAsync("ĐÀ NẴNG", default)).Count);
        Assert.Equal(new[] { first.TenantId }, await store.SearchIdsAsync("100%_", default));
        Assert.Equal(new[] { first.TenantId }, await store.SearchIdsAsync(first.TenantCode.ToLowerInvariant(), default));
        Assert.Empty(await store.SearchIdsAsync("not-found-fixture", default));
    }
}
