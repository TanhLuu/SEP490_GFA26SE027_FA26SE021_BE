using System.Net;
using System.Text.Json;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using BizConnect.PlatformTenant.IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests.Common;
[Collection(TestCollection.Name)]
public abstract class IntegrationTestBase : IAsyncLifetime
{
    private readonly PostgreSqlFixture fixture;
    protected IntegrationWebApplicationFactory Factory { get; }
    protected HttpClient Client { get; }
    protected IntegrationTestBase(PostgreSqlFixture fixture)
    { this.fixture = fixture; Factory = new(fixture); Client = Factory.CreateClient(); }
    public async Task InitializeAsync() => await fixture.ResetAsync();
    public async Task DisposeAsync() { Client.Dispose(); await Factory.DisposeAsync(); }
    protected void Authenticate(Guid? tenant = null, bool superAdmin = false, params string[] permissions)
    { Factory.Iam.Tenant = tenant; Factory.Iam.SuperAdmin = superAdmin; Factory.Iam.Permissions = permissions;
      Client.DefaultRequestHeaders.Authorization = new("Bearer", Factory.AccessToken()); }
    protected async Task<Tenant> SeedTenantAsync(TenantStatus status = TenantStatus.ACTIVE, string? subdomain = null)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>(); var now = DateTimeOffset.UtcNow;
        var tenant = new Tenant { TenantId = Guid.NewGuid(), TenantCode = "TEST_" + Guid.NewGuid().ToString("N")[..8],
            LegalName = "Integration association", Status = status, CreatedAt = now, UpdatedAt = now, Subdomain = subdomain,
            ActivatedAt = status == TenantStatus.ACTIVE ? now : null, ProvisionedAt = status == TenantStatus.ACTIVE ? now : null };
        db.Tenants.Add(tenant);
        db.TenantProfiles.Add(new TenantProfile { TenantId = tenant.TenantId, DisplayName = tenant.LegalName, UpdatedAt = now });
        await db.SaveChangesAsync(); return tenant;
    }
    protected async Task<SupportRequest> SeedSupportAsync(Tenant tenant)
    {
        using var scope = Factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        var request = new SupportRequest { SupportRequestId = Guid.NewGuid(), RecipientTenantId = tenant.TenantId,
            RequesterCompanyId = Guid.NewGuid(), RequesterAccountId = Guid.NewGuid(), Subject = "Integration support",
            Description = "Help", Status = SupportRequestStatus.OPEN, CreatedAt = DateTimeOffset.UtcNow };
        db.SupportRequests.Add(request); await db.SaveChangesAsync(); return request;
    }
    protected static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status, string? code = null)
    { Assert.Equal(status, response.StatusCode); if (code is not null) { using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(code, body.RootElement.GetProperty("code").GetString()); } }
}
