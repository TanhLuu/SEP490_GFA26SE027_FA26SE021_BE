using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Collection("PostgreSql verification")]
public sealed class AssociationDirectoryApiTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [PostgreSqlFact]
    public async Task Directory_ListsOnlyActiveAssociations_WithPublicIdentityOnly()
    {
        await using var factory = new PlatformTenantWebApplicationFactory(useRelationalDatabase: true);
        factory.Clock.SetUtcNow(new DateTimeOffset(2027, 8, 1, 9, 0, 0, TimeSpan.Zero));
        using var applicant = factory.CreateAuthenticatedClient(superAdmin: true, accountId: Guid.NewGuid());
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        using var reader = factory.CreateAuthenticatedClient(accountId: Guid.NewGuid());
        var tenantId = (await TenantActivationApiTests.CreateApprovedTenantAsync(factory, applicant, admin)).Tenant.TenantId;

        async Task<PagedResponse<AssociationDirectoryItemResponse>> List(string query = "") =>
            (await reader.GetFromJsonAsync<PagedResponse<AssociationDirectoryItemResponse>>("/api/associations" + query, Json))!;

        // Approved but PENDING (unpaid/unprovisioned) tenants are not open to membership discovery.
        Assert.DoesNotContain((await List()).Items, item => item.TenantId == tenantId);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            await db.Tenants.Where(t => t.TenantId == tenantId).ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, TenantStatus.ACTIVE));
        }
        var otherTenant = (await TenantActivationApiTests.CreateApprovedTenantAsync(factory, applicant, admin, "_DIR_TWO")).Tenant.TenantId;
        var hiddenTenant = (await TenantActivationApiTests.CreateApprovedTenantAsync(factory, applicant, admin, "_DIR_HIDDEN")).Tenant.TenantId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            await db.Tenants.Where(t => t.TenantId == otherTenant).ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, TenantStatus.ACTIVE));
        }
        var first = await List("?page=1&pageSize=1");
        var second = await List("?page=2&pageSize=1");
        Assert.Equal(2, first.TotalCount); Assert.Equal(2, first.TotalPages);
        Assert.NotEqual(Assert.Single(first.Items).TenantId, Assert.Single(second.Items).TenantId);
        Assert.Empty((await List("?page=3&pageSize=1")).Items);
        foreach (var status in Enum.GetValues<TenantStatus>().Where(s => s != TenantStatus.ACTIVE))
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            await db.Tenants.Where(t => t.TenantId == hiddenTenant).ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, status));
            Assert.DoesNotContain((await List()).Items, item => item.TenantId == hiddenTenant);
        }
        var listed = Assert.Single((await List()).Items, item => item.TenantId == tenantId);
        Assert.False(string.IsNullOrWhiteSpace(listed.DisplayName));
        Assert.Contains((await List("?search=" + Uri.EscapeDataString(listed.DisplayName[..4].ToUpperInvariant()))).Items, item => item.TenantId == tenantId);
        Assert.Empty((await List("?search=no-such-association")).Items);

        var raw = await reader.GetStringAsync("/api/associations");
        Assert.DoesNotContain("contact@example.com", raw);
        Assert.DoesNotContain("+84", raw);
        using var document = JsonDocument.Parse(raw);
        Assert.All(document.RootElement.GetProperty("items").EnumerateArray(), item =>
            Assert.Equal(new[] { "displayName", "shortName", "tenantId" }, item.EnumerateObject().Select(p => p.Name).Order()));

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            await db.Tenants.Where(t => t.TenantId == tenantId).ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, TenantStatus.CLOSING));
        }
        Assert.DoesNotContain((await List()).Items, item => item.TenantId == tenantId);

        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/associations")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await reader.GetAsync("/api/associations?pageSize=101")).StatusCode);
    }
}
