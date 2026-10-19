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
    private sealed class EnabledBenefits : Application.MembershipBenefits.IMemberBenefitBoundary
    {
        public Task<Application.MembershipBenefits.MemberBenefitResult> ConsumeAsync(Application.MembershipBenefits.MemberBenefitRequest request, CancellationToken ct) => Task.FromResult(new Application.MembershipBenefits.MemberBenefitResult(true, null, 0, null, null));
        public Task ReleaseAsync(Application.MembershipBenefits.MemberBenefitRequest request, CancellationToken ct) => Task.CompletedTask;
        public Task RegisterExistingAsync(Guid tenant, Guid company, string code, IReadOnlyList<string> references, CancellationToken ct) => Task.CompletedTask;
    }
    [Fact]
    public async Task AssociationOnlyPostRequiresOwnerExplicitScopeAndBothActiveMemberships()
    {
        var clock = new TestClock();
        await using var factory = new FoundationFactory(clock, memberBenefits: new EnabledBenefits()); await factory.InitializeAsync();
        var owner = Guid.NewGuid(); var member = Guid.NewGuid(); var outsider = Guid.NewGuid();
        var tenant = Guid.NewGuid(); var otherTenant = Guid.NewGuid();
        await SeedAsync(factory, owner, tenant); await SeedAsync(factory, member, tenant); await SeedAsync(factory, outsider, otherTenant);
        using var writer = Client(factory, owner); using var viewer = Client(factory, member); using var outside = Client(factory, outsider);
        var draft = await CreateAsync(writer, owner, Input([tenant]));
        Assert.Equal(HttpStatusCode.NotFound, (await viewer.GetAsync(TenantRoute(tenant) + "/" + draft.BusinessNeedId)).StatusCode);
        var post = await ReadSuccessAsync(await ChangeAsync(writer, owner, draft, "activate"));
        Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync(TenantRoute(tenant) + "/" + post.BusinessNeedId)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outside.GetAsync(TenantRoute(otherTenant) + "/" + post.BusinessNeedId)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outside.GetAsync(TenantRoute(tenant) + "/" + post.BusinessNeedId)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PutAsJsonAsync(OwnerRoute(owner) + "/" + post.BusinessNeedId, Update(post, [tenant]))).StatusCode);
        var paused = await ReadSuccessAsync(await ChangeAsync(writer, owner, post, "pause"));
        Assert.Equal(HttpStatusCode.NotFound, (await viewer.GetAsync(TenantRoute(tenant) + "/" + post.BusinessNeedId)).StatusCode);
        await ReadSuccessAsync(await ChangeAsync(writer, owner, paused, "close"));
    }

    [Fact]
    public async Task EmptyScopesAndRetiredVisibilityFieldsAreRejected()
    {
        await using var factory = new FoundationFactory(); await factory.InitializeAsync();
        var company = Guid.NewGuid(); var tenant = Guid.NewGuid(); await SeedAsync(factory, company, tenant);
        using var writer = Client(factory, company);
        Assert.Equal(HttpStatusCode.BadRequest, (await writer.PostAsJsonAsync(OwnerRoute(company), Input([]))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await writer.PostAsJsonAsync(OwnerRoute(company), new {
            title = "Post", description = "Description", needType = "BUY", visibility = "PUBLIC", associationScopeTenantIds = new[] { tenant }
        })).StatusCode);
    }
    private static BusinessNeedInput Input(IReadOnlyCollection<Guid> scopes) =>
        new("Need title", "Business need description", "BUY", AssociationScopeTenantIds: scopes);
    private static UpdateBusinessNeedInput Update(BusinessNeedView need, IReadOnlyCollection<Guid> scopes) =>
        new("Updated title", need.Description, need.NeedType, need.Version, scopes);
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
