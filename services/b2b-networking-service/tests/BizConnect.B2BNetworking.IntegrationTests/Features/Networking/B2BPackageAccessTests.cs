using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.GetMyBusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.Networking.Queries.GetIntroduction;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Infrastructure.External;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.IntegrationTests.Fixtures;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.B2BNetworking.IntegrationTests.Features.Networking;

/// <summary>The refusal must name the real reason: a missing membership is not a missing package.</summary>
[Collection(TestCollection.Name)]
[Trait("Flow", "MF03")]
public sealed class B2BPackageAccessTests : IAsyncLifetime
{
    private readonly PostgreSqlFixture fixture;
    private readonly IntegrationWebApplicationFactory factory;
    private readonly Guid own = Guid.NewGuid(), other = Guid.NewGuid(), tenant = Guid.NewGuid();
    public B2BPackageAccessTests(PostgreSqlFixture fixture) { this.fixture = fixture; factory = new(fixture); }
    public Task InitializeAsync() => fixture.ResetAsync();
    public async Task DisposeAsync() => await factory.DisposeAsync();

    [Fact]
    public async Task OwnPostsWithoutAnyActiveMembershipNameTheMembership()
    {
        await SeedAsync(own, "EXPIRED");
        await RefusedAsync("ACTIVE_MEMBERSHIP_REQUIRED", a => a.RequireAsync(new GetMyBusinessNeedsQuery(own), default));
    }

    [Fact]
    public async Task OwnPostsOfAMemberWithoutTheFeatureStillNameThePackage()
    {
        await SeedAsync(own, "ACTIVE");
        await RefusedAsync("B2B_PACKAGE_DISABLED", a => a.RequireAsync(new GetMyBusinessNeedsQuery(own), default));
        await AccessAsync(a => a.RequireAsync(new GetMyBusinessNeedsQuery(own), default), enabled: true);
    }

    [Fact]
    public Task AScannedCompanyWithoutMembershipIsNotReportedAsTheCallersMembership() =>
        RefusedAsync("ELIGIBLE_TARGET_COMPANY_REQUIRED", a => a.RequireCompanyAsync(other, default));

    [Fact]
    public async Task AnIntroductionWithoutACommonAssociationNamesBothCompanies()
    {
        await SeedAsync(own, "ACTIVE");
        var introduction = BusinessIntroductionRules.Send("BUSINESS", Guid.NewGuid(), own, other, null, null, factory.Clock.UtcNow);
        await WithDbAsync(async db => { db.BusinessIntroductions.Add(introduction); await db.SaveChangesAsync(); });
        await RefusedAsync("SAME_TENANT_MEMBERSHIP_REQUIRED",
            a => a.RequireAsync(new GetIntroductionQuery(own, introduction.IntroductionId), default));
    }

    private Task SeedAsync(Guid company, string status) => WithDbAsync(async db =>
    {
        db.Companies.Add(new CompanySearchProjection { CompanyId = company, DisplayName = "Company", Status = "ACTIVE", SourceVersion = 1, UpdatedAt = factory.Clock.UtcNow });
        db.Memberships.Add(new CompanyMembershipProjection { MembershipId = Guid.NewGuid(), CompanyId = company, TenantId = tenant, Status = status, SourceVersion = 1, UpdatedAt = factory.Clock.UtcNow });
        await db.SaveChangesAsync();
    });

    private async Task RefusedAsync(string code, Func<B2BPackageAccess, Task> act)
    {
        var error = await Assert.ThrowsAsync<RequestFailure>(() => AccessAsync(act, enabled: false));
        Assert.Equal((403, code), (error.Status, error.Code));
    }

    private Task AccessAsync(Func<B2BPackageAccess, Task> act, bool enabled) => WithDbAsync(async db =>
    {
        using var rsa = RSA.Create(2048);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["B2BAuthorities:platform-tenant-service:BaseUrl"] = "https://platform.integration.test/",
            ["B2BAuthorities:platform-tenant-service:AllowedAuthority"] = "platform.integration.test",
            ["B2BServiceAuthentication:Issuer"] = "integration", ["B2BServiceAuthentication:KeyId"] = "integration-key",
            ["B2BServiceAuthentication:PrivateKeyPem"] = rsa.ExportPkcs8PrivateKeyPem()
        }).Build();
        using var http = new HttpClient(new Capability(tenant, enabled));
        await act(new(db, new(http, config), new Owner(own), factory.External));
    });

    private async Task WithDbAsync(Func<B2BNetworkingDbContext, Task> action)
    { using var scope = factory.Services.CreateScope(); await action(scope.ServiceProvider.GetRequiredService<B2BNetworkingDbContext>()); }

    private sealed class Capability(Guid tenant, bool enabled) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new
            { tenantId = tenant, code = "B2B_NETWORKING", isEnabled = enabled, evaluatedAt = DateTimeOffset.UtcNow, validUntil = DateTimeOffset.UtcNow.AddSeconds(5) }) });
    }

    private sealed class Owner(Guid company) : ICurrentActor
    {
        public Guid? AccountId { get; } = Guid.NewGuid();
        public string? Role => "BUSINESS_OWNER";
        public string? ScopeType => "COMPANY";
        public Guid? TenantId => null;
        public Guid? CompanyId => company;
        public IReadOnlySet<string> Permissions { get; } = new HashSet<string>();
    }
}
