using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using BizConnect.PlatformTenant.IntegrationTests.Common;
using BizConnect.PlatformTenant.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests.Features.AssociationDirectory;

public sealed class AssociationSearchTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact, Trait("Flow", "MF01")]
    public async Task AdminSearchFiltersBeforeCountingAndPaging()
    {
        var target = await SeedTenantAsync();
        await SeedTenantAsync();
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        var row = await db.Tenants.SingleAsync(x => x.TenantId == target.TenantId);
        row.LegalName = "Hiệp hội Hòa Bình";
        row.CreatedAt = row.CreatedAt.AddDays(-1);
        await db.SaveChangesAsync();
        Authenticate(superAdmin: true);
        foreach (var term in new[] { "hòa bình", "HOA BINH", target.TenantCode })
        {
            var page = await Client.GetFromJsonAsync<JsonElement>($"/api/admin/tenants?page=1&pageSize=1&search={Uri.EscapeDataString(term)}");
            Assert.Equal(1, page.GetProperty("totalCount").GetInt32());
            Assert.Equal(target.TenantId, page.GetProperty("items")[0].GetProperty("tenantId").GetGuid());
        }
    }

    [Fact, Trait("Flow", "MF02")]
    public async Task SignedInAccountFindsActiveAssociationWithoutAMembership()
    {
        var active = await SeedTenantAsync(subdomain: "demo-hb");
        var inactive = await SeedTenantAsync(TenantStatus.SUSPENDED);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        foreach (var row in await db.TenantProfiles.Where(p => p.TenantId == active.TenantId || p.TenantId == inactive.TenantId).ToListAsync())
        {
            row.DisplayName = "Hiệp hội Doanh nghiệp Hòa Bình";
            row.ShortName = "ĐNHB";
        }
        await db.SaveChangesAsync();
        Authenticate();

        foreach (var term in new[] { "hòa bình", "Hòa Bình", "Hoà Bình", "hoa binh", "HÒA  BÌNH", "Ho\u0300a Bi\u0300nh", "Hòa\u00a0Bình", "dnhb", "DEMO-HB" })
        {
            var search = Uri.EscapeDataString(term).Replace("%20", "+");
            var result = await Client.GetFromJsonAsync<JsonElement>($"/api/associations?search={search}&page=1&pageSize=1");
            Assert.Equal(1, result.GetProperty("totalCount").GetInt32());
            Assert.Equal(active.TenantId, result.GetProperty("items")[0].GetProperty("tenantId").GetGuid());
        }
    }
}
