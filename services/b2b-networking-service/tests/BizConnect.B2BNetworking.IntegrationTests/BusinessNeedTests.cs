using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BizConnect.B2BNetworking.API.Controllers;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.BusinessNeeds;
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
    private static string OwnerRoute(Guid company) => $"/api/companies/{company}/b2b/needs";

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

    private sealed class TestClock : IClock
    {
        public DateTimeOffset Now { get; set; } = new(2026, 10, 7, 10, 0, 0, TimeSpan.Zero);
        public DateTimeOffset UtcNow => Now;
    }
}
