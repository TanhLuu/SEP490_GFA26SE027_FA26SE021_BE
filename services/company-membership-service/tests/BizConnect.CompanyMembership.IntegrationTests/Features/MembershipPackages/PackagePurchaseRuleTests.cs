using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.IntegrationTests.Common;
using BizConnect.CompanyMembership.IntegrationTests.Fixtures;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests.Features.MembershipPackages;

public sealed class PackagePurchaseRuleTests(PostgreSqlFixture fixture) : CompanyMembershipTestBase(fixture)
{
    [Fact]
    public async Task PurchasePackage_WhenPendingPurchaseExists_Returns409PendingPurchaseExists()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var companyId = Guid.NewGuid();

        await ProvisionTenantAsync(tenantId);
        await SeedCompanyAsync(companyId);

        var (package, version) = await SeedPackageAsync(tenantId);
        var membership = await SeedMembershipAsync(tenantId, companyId, package.PackageId);

        // Seed a pending purchase subscription
        await SeedSubscriptionAsync(tenantId, membership.MembershipId, version.PackageVersionId, PackageSubscriptionStatus.PENDING);

        var token = TestIamIdentity.RegisterBusinessOwner(companyId);
        AuthenticateAs(token);

        var request = new PackagePurchaseInput
        {
            PackageVersionId = version.PackageVersionId,
            ClientRequestId = Guid.NewGuid()
        };

        // Act
        var response = await Client.PostAsJsonAsync(
            $"/api/companies/{companyId}/memberships/{membership.MembershipId}/package-subscriptions",
            request);

        // Assert
        await AssertErrorAsync(response, HttpStatusCode.Conflict, "PENDING_PACKAGE_PURCHASE_EXISTS");
        await AssertNoAdditionalPurchaseAsync(tenantId, membership.MembershipId);
    }

    [Fact]
    public async Task PurchasePackage_WhenPrepaidTermAlreadyExists_Returns409ScheduledPackagePurchaseExists()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var companyId = Guid.NewGuid();

        await ProvisionTenantAsync(tenantId);
        await SeedCompanyAsync(companyId);

        var (package, version) = await SeedPackageAsync(tenantId);
        var membership = await SeedMembershipAsync(tenantId, companyId, package.PackageId);

        // Seed a prepaid purchase subscription starting in the future
        var futureStart = DateTimeOffset.UtcNow.AddMonths(1);
        await SeedSubscriptionAsync(tenantId, membership.MembershipId, version.PackageVersionId, PackageSubscriptionStatus.PAID, startsAt: futureStart);

        var token = TestIamIdentity.RegisterBusinessOwner(companyId);
        AuthenticateAs(token);

        var request = new PackagePurchaseInput
        {
            PackageVersionId = version.PackageVersionId,
            ClientRequestId = Guid.NewGuid()
        };

        // Act
        var response = await Client.PostAsJsonAsync(
            $"/api/companies/{companyId}/memberships/{membership.MembershipId}/package-subscriptions",
            request);

        // Assert
        await AssertErrorAsync(response, HttpStatusCode.Conflict, "SCHEDULED_PACKAGE_PURCHASE_EXISTS");
        await AssertNoAdditionalPurchaseAsync(tenantId, membership.MembershipId);
    }

    [Fact]
    public async Task PurchasePackage_ReplayedRequest_ReusesPendingPurchaseAndInvoice()
    {
        var tenant = Guid.NewGuid();
        var company = Guid.NewGuid();
        await ProvisionTenantAsync(tenant);
        await SeedCompanyAsync(company);
        var (package, version) = await SeedPackageAsync(tenant);
        var membership = await SeedMembershipAsync(tenant, company, package.PackageId);
        DateTimeOffset? endsBefore;
        using (var tenantScope = TenantData.ForTenant(tenant))
        using (var readScope = Factory.Services.CreateScope())
            endsBefore = await readScope.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>()
                .Memberships.Where(x => x.MembershipId == membership.MembershipId).Select(x => x.EndsAt).SingleAsync();
        AuthenticateAs(TestIamIdentity.RegisterBusinessOwner(company));
        var input = new PackagePurchaseInput { PackageVersionId = version.PackageVersionId, ClientRequestId = Guid.NewGuid() };
        var route = $"/api/companies/{company}/memberships/{membership.MembershipId}/package-subscriptions";

        using var first = await Client.PostAsJsonAsync(route, input);
        using var second = await Client.PostAsJsonAsync(route, input);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        using var result = JsonDocument.Parse(await second.Content.ReadAsStringAsync());
        Assert.Equal("PROVISIONED", result.RootElement.GetProperty("invoiceProvisioningStatus").GetString());
        Assert.Equal(1, Factory.BillingClient.CreateCalls);
        using var dataScope = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>();
        var saved = Assert.Single(await db.MembershipPackageSubscriptions.ToListAsync());
        Assert.Equal(input.ClientRequestId, saved.ClientRequestId);
        Assert.Equal(PackageSubscriptionStatus.PENDING, saved.Status);
        Assert.NotNull(saved.BillingInvoiceId);
        var current = await db.Memberships.SingleAsync(x => x.MembershipId == membership.MembershipId);
        Assert.Equal(membership.Status, current.Status);
        Assert.Equal(endsBefore, current.EndsAt);
    }

    private async Task AssertNoAdditionalPurchaseAsync(Guid tenant, Guid membership)
    {
        Assert.Equal(0, Factory.BillingClient.CreateCalls);
        using var dataScope = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>();
        Assert.Single(await db.MembershipPackageSubscriptions.Where(x => x.MembershipId == membership).ToListAsync());
        Assert.Empty(await db.OutboxMessages.ToListAsync());
    }
}
