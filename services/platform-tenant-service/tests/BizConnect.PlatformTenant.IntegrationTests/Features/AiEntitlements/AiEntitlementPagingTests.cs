using BizConnect.PlatformTenant.Application.Features.AiEntitlements;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using BizConnect.PlatformTenant.IntegrationTests.Common;
using BizConnect.PlatformTenant.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests.Features.AiEntitlements;

public sealed class AiEntitlementPagingTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task PageSkipsUnprovisionedTenantsButIncludesRevocations()
    {
        await SeedTenantAsync(TenantStatus.PENDING);
        await SeedTenantAsync();
        var suspended = await SeedTenantAsync();
        var closed = await SeedTenantAsync();
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        (await db.Tenants.SingleAsync(t => t.TenantId == suspended.TenantId)).Status = TenantStatus.SUSPENDED;
        (await db.Tenants.SingleAsync(t => t.TenantId == closed.TenantId)).Status = TenantStatus.CLOSED;
        await db.SaveChangesAsync();

        var store = scope.ServiceProvider.GetRequiredService<IAiEntitlementStore>();
        var first = await store.PageAsync(null, 1, default);
        var rest = await store.PageAsync(Assert.Single(first), 10, default);
        var expected = await db.Tenants.Where(t => t.Status != TenantStatus.PENDING)
            .OrderBy(t => t.TenantId).Select(t => t.TenantId).ToArrayAsync();
        Assert.Equal(expected, first.Concat(rest));
    }
}
