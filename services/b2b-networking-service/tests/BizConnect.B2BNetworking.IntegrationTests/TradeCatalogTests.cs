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

    private static HttpClient Client(FoundationFactory factory, Guid company, string role) {
        var client = factory.CreateClient(); client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", FoundationFactory.Token(company, role: role)); return client;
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
