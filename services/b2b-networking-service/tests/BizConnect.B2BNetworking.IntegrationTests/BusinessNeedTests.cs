using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.B2BNetworking.API.Controllers;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.BusinessNeeds;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.B2BNetworking.IntegrationTests;

public sealed class BusinessNeedTests
{
    [Fact]
    public async Task BusinessNeed_FullFlow_CreateActivateDiscoverUpdateClose()
    {
        var clock = new TestClock();
        await using var factory = new FoundationFactory(clock); await factory.InitializeAsync();
        var owner = Guid.NewGuid(); var member = Guid.NewGuid(); var tenant = Guid.NewGuid(); var second = Guid.NewGuid(); var wrong = Guid.NewGuid();
        await SeedAsync(factory, owner, tenant, second); await SeedAsync(factory, member, tenant, second, wrong);
        using var client = Client(factory, owner); using var viewer = Client(factory, member);
        var correlation = Guid.NewGuid().ToString("D");
        client.DefaultRequestHeaders.Add("X-Correlation-Id", correlation);
        using (var invalid = factory.CreateClient())
        {
            invalid.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", FoundationFactory.Token(owner, key: "wrong-key"));
            invalid.DefaultRequestHeaders.Add("X-Role", "BUSINESS_OWNER");
            invalid.DefaultRequestHeaders.Add("X-Company", owner.ToString());
            Assert.Equal(HttpStatusCode.Unauthorized, (await invalid.GetAsync(OwnerRoute(owner))).StatusCode);
            invalid.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", FoundationFactory.Token(owner, expired: true));
            Assert.Equal(HttpStatusCode.Unauthorized, (await invalid.GetAsync(OwnerRoute(owner))).StatusCode);
        }
        factory.Iam.Unavailable = true;
        using (var unavailable = await client.GetAsync(OwnerRoute(owner)))
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
            Assert.Equal(correlation, unavailable.Headers.GetValues("X-Correlation-Id").Single());
        }
        factory.Iam.Unavailable = false;
        var need = await CreateAsync(client, owner, Input("ASSOCIATION_SCOPED", [tenant, tenant]));
        Assert.Equal("DRAFT", need.Status); Assert.Equal(0, need.Version); Assert.Single(need.AssociationScopeTenantIds);
        Assert.Empty((await viewer.GetFromJsonAsync<PagedResult<BusinessNeedView>>(TenantRoute(tenant)))!.Items);
        need = await ReadSuccessAsync(await ChangeAsync(client, owner, need, "activate"));
        Assert.Equal("ACTIVE", need.Status); Assert.Equal(1, need.Version);
        Assert.Equal(need.BusinessNeedId, Assert.Single((await viewer.GetFromJsonAsync<PagedResult<BusinessNeedView>>(TenantRoute(tenant)))!.Items).BusinessNeedId);
        Assert.Equal(HttpStatusCode.NotFound, (await viewer.GetAsync(TenantRoute(wrong) + "/" + need.BusinessNeedId)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ChangeAsync(viewer, owner, need, "close")).StatusCode);

        var update = Update(need, [second]);
        factory.Sql.FailOutboxWrites = true;
        Assert.Equal(HttpStatusCode.InternalServerError, (await client.PutAsJsonAsync(OwnerRoute(owner) + "/" + need.BusinessNeedId, update)).StatusCode);
        factory.Sql.FailOutboxWrites = false;
        await factory.InspectAsync(async db =>
        {
            Assert.Equal(1, (await db.BusinessNeeds.SingleAsync()).Version);
            Assert.Equal(tenant, (await db.BusinessNeedScopes.SingleAsync()).TenantId);
            Assert.Equal(2, await db.Outbox.CountAsync());
        });
        need = await ReadSuccessAsync(await client.PutAsJsonAsync(OwnerRoute(owner) + "/" + need.BusinessNeedId, update));
        Assert.Equal(2, need.Version); Assert.Equal(second, Assert.Single(need.AssociationScopeTenantIds));
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync(OwnerRoute(owner) + "/" + need.BusinessNeedId, update)).StatusCode);
        Assert.Empty((await viewer.GetFromJsonAsync<PagedResult<BusinessNeedView>>(TenantRoute(tenant)))!.Items);
        Assert.Single((await viewer.GetFromJsonAsync<PagedResult<BusinessNeedView>>(TenantRoute(second)))!.Items);
        need = await ReadSuccessAsync(await ChangeAsync(client, owner, need, "close"));
        Assert.Equal("CLOSED", need.Status); Assert.Equal(3, need.Version);
        Assert.Empty((await viewer.GetFromJsonAsync<PagedResult<BusinessNeedView>>(TenantRoute(second)))!.Items);
        Assert.Equal(HttpStatusCode.BadRequest, (await ChangeAsync(client, owner, need, "activate")).StatusCode);
        await factory.InspectAsync(async db =>
        {
            Assert.Single(await db.BusinessNeeds.ToListAsync()); Assert.Single(await db.BusinessNeedScopes.ToListAsync());
            Assert.Equal(4, await db.Outbox.CountAsync());
            Assert.All(await db.Outbox.ToListAsync(), x => { Assert.Equal("PENDING", x.Status); Assert.DoesNotContain("Business need description", x.Payload); });
        });
        var external = Guid.NewGuid(); await SeedAsync(factory, external, Guid.NewGuid());
        using var outside = Client(factory, external);
        var scoped = await CreateActiveAsync(client, owner, Input("ASSOCIATION_SCOPED", [tenant]));
        Assert.DoesNotContain((await outside.GetFromJsonAsync<PagedResult<BusinessNeedView>>(TenantRoute(second)))!.Items, x => x.BusinessNeedId == scoped.BusinessNeedId);
        var cross = await CreateActiveAsync(client, owner, Input("CROSS_ASSOCIATION_OPT_IN", [tenant]));
        var publicNeed = await CreateActiveAsync(client, owner, Input("PUBLIC"));
        var visible = (await outside.GetFromJsonAsync<PagedResult<BusinessNeedView>>(TenantRoute(second)))!.Items;
        Assert.Contains(visible, x => x.BusinessNeedId == cross.BusinessNeedId);
        Assert.Contains(visible, x => x.BusinessNeedId == publicNeed.BusinessNeedId);
        Assert.DoesNotContain(visible, x => x.BusinessNeedId == scoped.BusinessNeedId);
        Assert.Equal(HttpStatusCode.Forbidden, (await outside.PostAsJsonAsync(OwnerRoute(owner) + "/" + publicNeed.BusinessNeedId + "/close", new BusinessNeedVersionInput(publicNeed.Version))).StatusCode);

    }


    private static BusinessNeedInput Input(string visibility = "PRIVATE", IReadOnlyCollection<Guid>? scopes = null) =>
        new("Need title", "Business need description", "BUY", visibility, AssociationScopeTenantIds: scopes);
    private static UpdateBusinessNeedInput Update(BusinessNeedView need, IReadOnlyCollection<Guid> scopes) =>
        new("Updated title", need.Description, need.NeedType, need.Visibility, need.Version, need.ValidFrom, need.ValidUntil, scopes);
    private static string OwnerRoute(Guid company) => $"/api/companies/{company}/b2b/needs";
    private static string TenantRoute(Guid tenant) => $"/api/tenants/{tenant}/b2b/needs";
    private static HttpClient Client(FoundationFactory factory, Guid company, string role = "BUSINESS_OWNER")
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", FoundationFactory.Token(company, role: role));
        return client;
    }
    private static async Task SeedAsync(FoundationFactory factory, Guid company, params Guid[] tenants)
    {
        await factory.SendAsync(FoundationFactory.Company(company));
        foreach (var tenant in tenants) await factory.SendAsync(FoundationFactory.Membership(tenant, company));
    }
    private static async Task<BusinessNeedView> CreateAsync(HttpClient client, Guid company, BusinessNeedInput input)
    {
        var response = await client.PostAsJsonAsync(OwnerRoute(company), input);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<BusinessNeedView>())!;
    }
    private static async Task<BusinessNeedView> CreateActiveAsync(HttpClient client, Guid company, BusinessNeedInput input)
    {
        var created = await CreateAsync(client, company, input);
        return await ReadSuccessAsync(await ChangeAsync(client, company, created, "activate"));
    }
    private static Task<HttpResponseMessage> ChangeAsync(HttpClient client, Guid company, BusinessNeedView need, string action) =>
        client.PostAsJsonAsync(OwnerRoute(company) + "/" + need.BusinessNeedId + "/" + action, new BusinessNeedVersionInput(need.Version));
    private static async Task<BusinessNeedView> ReadSuccessAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<BusinessNeedView>())!;
    }
    private sealed class TestClock : IClock
    {
        public DateTimeOffset Now { get; set; } = new(2026, 10, 7, 10, 0, 0, TimeSpan.Zero);
        public DateTimeOffset UtcNow => Now;
    }
}
