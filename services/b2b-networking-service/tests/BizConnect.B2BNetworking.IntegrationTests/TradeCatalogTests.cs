using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.BusinessNeeds;
using BizConnect.B2BNetworking.Domain;
using Xunit;
namespace BizConnect.B2BNetworking.IntegrationTests;
public sealed class TradeCatalogTests
{
    private sealed record UnitView(Guid MeasurementUnitId, string Code, string Name, bool IsActive, long Version);
    private const string Units = "/api/admin/measurement-units";
    private static HttpClient Client(FoundationFactory factory, Guid company, string role) {
        var client = factory.CreateClient(); client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", FoundationFactory.Token(company, role: role)); return client;
    }
    [Fact]
    public async Task OnlyLivePlatformAdminWithMfaCanManageUnits()
    {
        await using var f = new FoundationFactory(); await f.InitializeAsync();
        foreach (var role in new[] { "BUSINESS_OWNER", "ASSOCIATION_ADMIN" }) {
            using var other = Client(f, Guid.NewGuid(), role);
            Assert.Equal(HttpStatusCode.Forbidden, (await other.PostAsJsonAsync(Units, new MeasurementUnitInput("Cái"))).StatusCode);
        }
        using var admin = Client(f, Guid.NewGuid(), "SUPER_ADMIN");
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync(Units, new MeasurementUnitInput("Cái"))).StatusCode);
        f.Iam.MfaVerified = false;
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(Units)).StatusCode);
    }
    [Fact]
    public async Task UsedUnitsKeepExistingPostsReadableButCannotBeDeletedOrSelectedAfterDeactivation()
    {
        await using var f = new FoundationFactory(); await f.InitializeAsync();
        var company = Guid.NewGuid(); var tenant = Guid.NewGuid();
        await f.SendAsync(FoundationFactory.Company(company)); await f.SendAsync(FoundationFactory.Membership(tenant, company));
        using var admin = Client(f, Guid.NewGuid(), "SUPER_ADMIN"); using var owner = Client(f, company, "BUSINESS_OWNER");
        var unit = await Read<UnitView>(await admin.PostAsJsonAsync(Units, new MeasurementUnitInput("Cái")), HttpStatusCode.Created);
        var endpoint = $"/api/companies/{company}/b2b/needs";
        var trade = new { priceBasis = "PER_UNIT", price = 12000, quantity = 100, unitId = unit.MeasurementUnitId };
        var post = await Read<BusinessNeedView>(await owner.PostAsJsonAsync(endpoint, new { title = "Mua hộp giấy", description = "Bao bì thực phẩm", needType = "BUY", associationScopeTenantIds = new[] { tenant }, trade }), HttpStatusCode.Created);
        Assert.Matches("^DVT-[0-9A-F]{32}$",unit.Code);
        Assert.Equal(100m, post.Trade!.Quantity); Assert.Equal("Cái", post.UnitName);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"{Units}/{unit.MeasurementUnitId}?expectedVersion=0")).StatusCode);
        var changed = await Read<UnitView>(await admin.PutAsJsonAsync($"{Units}/{unit.MeasurementUnitId}", new MeasurementUnitInput("Chiếc", false, 0)));
        Assert.Equal(1, changed.Version);
        Assert.Equal(unit.Code,changed.Code);
        Assert.Equal("Chiếc", (await Read<BusinessNeedView>(await owner.GetAsync($"{endpoint}/{post.BusinessNeedId}"))).UnitName);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(endpoint, new { title = "Bài mới", description = "Mô tả", needType = "BUY", associationScopeTenantIds = new[] { tenant }, trade })).StatusCode);
        Assert.Empty((await Read<PagedResult<MeasurementUnit>>(await owner.GetAsync("/api/measurement-units"))).Items);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsJsonAsync($"{Units}/{unit.MeasurementUnitId}", new MeasurementUnitInput("Cái", true, 0))).StatusCode);
        var edited = await Read<BusinessNeedView>(await owner.PutAsJsonAsync($"{endpoint}/{post.BusinessNeedId}", new { title = "Bài đã sửa", description = post.Description, needType = "BUY", expectedVersion = post.Version, associationScopeTenantIds = new[] { tenant } }));
        Assert.Equal(post.Trade, edited.Trade); // An older client omitting trade must not erase it.
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.DeleteAsync($"{Units}/{unit.MeasurementUnitId}")).StatusCode);
        var unused = await Read<UnitView>(await admin.PostAsJsonAsync(Units, new MeasurementUnitInput("Lon")), HttpStatusCode.Created);
        var switched=await Read<BusinessNeedView>(await owner.PutAsJsonAsync($"{endpoint}/{post.BusinessNeedId}",new {title=edited.Title,description=edited.Description,needType="BUY",expectedVersion=edited.Version,associationScopeTenantIds=new[]{tenant},trade=new {quantity=10,unitId=unused.MeasurementUnitId}}));
        Assert.Equal("Lon",switched.UnitName);
        Assert.Equal(HttpStatusCode.Conflict,(await admin.DeleteAsync($"{Units}/{unused.MeasurementUnitId}?expectedVersion=0")).StatusCode);
        var empty=await Read<UnitView>(await admin.PostAsJsonAsync(Units,new MeasurementUnitInput("Thùng")),HttpStatusCode.Created);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"{Units}/{empty.MeasurementUnitId}?expectedVersion=0")).StatusCode);
    }
    [Fact]
    public async Task ServerGeneratesDistinctCodesAndRejectsClientAssignedCodes()
    {
        await using var f=new FoundationFactory();await f.InitializeAsync();
        using var admin=Client(f,Guid.NewGuid(),"SUPER_ADMIN");
        Assert.Equal(HttpStatusCode.BadRequest,(await admin.PostAsJsonAsync(Units,new {name="Cái",code="MANUAL"})).StatusCode);
        var first=await Read<UnitView>(await admin.PostAsJsonAsync(Units,new {name="Cái"}),HttpStatusCode.Created);
        var second=await Read<UnitView>(await admin.PostAsJsonAsync(Units,new {name="Lon"}),HttpStatusCode.Created);
        Assert.NotEqual(first.Code,second.Code);
        Assert.Equal("DVT-"+first.MeasurementUnitId.ToString("N").ToUpperInvariant(),first.Code);
    }
    [Fact]
    public async Task EditingLegacyUnitKeepsItsOriginalCode()
    {
        await using var f=new FoundationFactory();await f.InitializeAsync();
        using var admin=Client(f,Guid.NewGuid(),"SUPER_ADMIN");
        var unit=await Read<UnitView>(await admin.PostAsJsonAsync(Units,new {name="Cái"}),HttpStatusCode.Created);
        using(var scope=f.Services.CreateScope()) {
            var db=scope.ServiceProvider.GetRequiredService<B2BNetworkingDbContext>();
            var entity=await db.MeasurementUnits.SingleAsync(x=>x.MeasurementUnitId==unit.MeasurementUnitId);
            db.Entry(entity).Property(x=>x.Code).CurrentValue="CAI";
            await db.SaveChangesAsync();
        }
        var edited=await Read<UnitView>(await admin.PutAsJsonAsync($"{Units}/{unit.MeasurementUnitId}",new {name="Chiếc",expectedVersion=0}));
        Assert.Equal("CAI",edited.Code);Assert.Equal("Chiếc",edited.Name);
    }
    private static async Task<T> Read<T>(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK) {
        Assert.True(response.StatusCode == expected, $"Expected {expected}: {await response.Content.ReadAsStringAsync()}"); return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    [Fact]
    public async Task MinimalPostAcceptsOptionalPriceAndDeliveryButRejectsRetiredInput()
    {
        await using var f = new FoundationFactory(); await f.InitializeAsync();
        var company = Guid.NewGuid(); var tenant = Guid.NewGuid();
        await f.SendAsync(FoundationFactory.Company(company)); await f.SendAsync(FoundationFactory.Membership(tenant, company));
        using var owner = Client(f, company, "BUSINESS_OWNER");
        var endpoint = $"/api/companies/{company}/b2b/needs";
        var input = new { title = "Mua hộp giấy", description = "Ghi quy cách và chứng nhận trong mô tả", needType = "BUY", associationScopeTenantIds = new[] { tenant } };
        var minimal = await Read<BusinessNeedView>(await owner.PostAsJsonAsync(endpoint, input), HttpStatusCode.Created);
        Assert.Null(minimal.Trade!.Price);
        var updated = await Read<BusinessNeedView>(await owner.PutAsJsonAsync($"{endpoint}/{minimal.BusinessNeedId}", new {
            input.title, input.description, input.needType, input.associationScopeTenantIds,
            expectedVersion = minimal.Version, trade = new { price = 1200000, location = "Hà Nội", requiredUntil = DateTimeOffset.UtcNow.AddDays(-1) }
        }));
        Assert.Equal(1200000, updated.Trade!.Price);
        Assert.Equal("Hà Nội", updated.Trade.Location);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(endpoint, new {
            input.title, input.description, input.needType, input.associationScopeTenantIds, validFrom = DateTimeOffset.UtcNow
        })).StatusCode);
        foreach (var removed in new[] { "offeringName", "industryId", "industryName", "priceMode", "priceFrom", "priceTo", "requirements" })
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(endpoint, new {
                input.title, input.description, input.needType, input.associationScopeTenantIds,
                trade = new Dictionary<string, object?> { [removed] = null }
            })).StatusCode);
        var cleared = await Read<BusinessNeedView>(await owner.PutAsJsonAsync($"{endpoint}/{minimal.BusinessNeedId}", new {
            input.title, input.description, input.needType, input.associationScopeTenantIds,
            expectedVersion = updated.Version, trade = new { }
        }));
        Assert.Null(cleared.Trade!.Price); Assert.Null(cleared.Trade.Location);
    }
}
