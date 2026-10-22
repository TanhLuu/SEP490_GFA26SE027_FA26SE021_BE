using System.Net;
using System.Net.Http.Json;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Catalog;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.B2BNetworking.IntegrationTests.PostgreSql;

[Collection("PostgresVerification"), Trait("Category", "PostgresVerification")]
public sealed class CompanyCatalogTests(PostgresFixture fixture)
{
    [Fact]
    public async Task Catalog_http_ownership_hidden_visibility_and_tenant_membership_are_enforced()
    {
        await using var database = await fixture.DatabaseAsync();
        var world = await PostgresCases.Seed(database);
        await using var factory = PostgresCases.Factory(database, world);
        using var owner = PostgresCases.Client(factory, world.A, world.AccountA);
        using var viewer = PostgresCases.Client(factory, world.B, world.AccountB);
        var root = PostgresCases.Root(world.A) + "/catalog";
        var created = await PostgresCases.Ok<CatalogItemView>(owner.PostAsJsonAsync(root,
            new { kind = "PRODUCT", name = "Sản phẩm kiểm thử", price = 12000 }), HttpStatusCode.Created);
        Assert.Equal(world.A, created.CompanyId);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PutAsJsonAsync($"{root}/{created.CatalogItemId}",
            new { kind = created.Kind, name = "Không được sửa", status = "HIDDEN", expectedVersion = created.Version })).StatusCode);
        var discovery = $"/api/tenants/{world.Tenant}/b2b/companies/{world.A}/catalog";
        Assert.Single((await PostgresCases.Ok<PagedResult<CatalogItemView>>(viewer.GetAsync(discovery))).Items);
        var hidden = await PostgresCases.Ok<CatalogItemView>(owner.PutAsJsonAsync($"{root}/{created.CatalogItemId}",
            new { kind = created.Kind, name = created.Name, status = "HIDDEN", expectedVersion = created.Version }));
        Assert.Equal(created.Version + 1, hidden.Version);
        Assert.Empty((await PostgresCases.Ok<PagedResult<CatalogItemView>>(viewer.GetAsync(discovery))).Items);
        Assert.Equal("HIDDEN", Assert.Single((await PostgresCases.Ok<PagedResult<CatalogItemView>>(owner.GetAsync(root))).Items).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PutAsJsonAsync($"{root}/{created.CatalogItemId}",
            new { kind = created.Kind, name = created.Name, status = "ACTIVE", expectedVersion = created.Version })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.GetAsync($"/api/tenants/{Guid.NewGuid()}/b2b/companies/{world.A}/catalog")).StatusCode);
        await using var db = database.Context();
        var membership = await db.Memberships.SingleAsync(x => x.CompanyId == world.A && x.TenantId == world.Tenant);
        membership.Status = "SUSPENDED"; await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await viewer.GetAsync(discovery)).StatusCode);
    }

    [Fact]
    public async Task Store_checks_unit_references_and_concurrent_updates_without_losing_changes()
    {
        await using var database = await fixture.DatabaseAsync();
        var company = Guid.NewGuid(); var now = PostgresCases.Now;
        var unit = MeasurementUnit.Create("Thùng", true, now);
        var item = CompanyCatalogItem.Create(company, "PRODUCT", "Hộp giấy", null, 2000, unit.MeasurementUnitId, now);
        await using (var seed = database.Context())
        { seed.MeasurementUnits.Add(unit); seed.CompanyCatalogItems.Add(item); await seed.SaveChangesAsync(); }
        await using var first = database.Context(); await using var second = database.Context();
        var firstStore = new CompanyCatalogStore(first); var secondStore = new CompanyCatalogStore(second);
        var a = (await firstStore.FindAsync(company, item.CatalogItemId, default))!;
        var b = (await secondStore.FindAsync(company, item.CatalogItemId, default))!;
        a.Update("PRODUCT", "Bản mới", null, 2100, unit.MeasurementUnitId, "ACTIVE", 1, now.AddMinutes(1));
        b.Update("PRODUCT", "Bản xung đột", null, 2200, unit.MeasurementUnitId, "ACTIVE", 1, now.AddMinutes(1));
        await firstStore.SaveAsync(default);
        var conflict = await Assert.ThrowsAsync<RequestFailure>(() => secondStore.SaveAsync(default));
        Assert.Equal(409, conflict.Status);
        await using var check = database.Context();
        Assert.Equal("Bản mới", (await check.CompanyCatalogItems.SingleAsync()).Name);
        var store = new CompanyCatalogStore(check);
        Assert.Empty((await store.ListAsync(Guid.NewGuid(), true, new Pagination(1, 20), default)).Items);
        Assert.Equal(422, (await Assert.ThrowsAsync<RequestFailure>(() => store.ValidateUnitAsync(Guid.NewGuid(), null, default))).Status);
    }
}
