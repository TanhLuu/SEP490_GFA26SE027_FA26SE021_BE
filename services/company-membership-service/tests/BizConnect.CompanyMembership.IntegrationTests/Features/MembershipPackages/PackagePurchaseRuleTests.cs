using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.IntegrationTests.Common;
using BizConnect.CompanyMembership.IntegrationTests.Fixtures;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using BizConnect.CompanyMembership.Infrastructure.Persistence.AssociationMigrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests.Features.MembershipPackages;

[Trait("Flow", "MF02")]
public sealed class PackagePurchaseRuleTests(PostgreSqlFixture fixture) : CompanyMembershipTestBase(fixture)
{
    [Fact]
    public async Task MemberAndPackageFiltersApplyBeforePagination()
    {
        var tenant = Guid.NewGuid();
        await ProvisionTenantAsync(tenant);
        var (package, _) = await SeedPackageAsync(tenant);
        var (other, _) = await SeedPackageAsync(tenant);
        var first = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var company = Guid.NewGuid();
        await SeedCompanyAsync(first, "Công ty Tây Bắc");
        await SeedCompanyAsync(company, "Đối tác Hòa Bình");
        await SeedMembershipAsync(tenant, first, other.PackageId);
        await SeedMembershipAsync(tenant, company, package.PackageId);
        using var data = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>();
        (await db.MembershipPackages.SingleAsync(x => x.PackageId == package.PackageId)).Name = "Ưu đãi đặc biệt";
        await db.SaveChangesAsync();
        var store = scope.ServiceProvider.GetRequiredService<BizConnect.CompanyMembership.Application.Features.Memberships.IMembershipStore>();
        var members = await store.MembersAsync(tenant, null, null, "doi tac hoa binh", 1, 1, default);
        Assert.Equal(1, members.Total);
        Assert.Equal(company, Assert.Single(members.Items).CompanyId);
        var packages = await store.PackagesAsync(tenant, null, 1, 1, default, "UU DAI", "YEARLY");
        Assert.Equal(1, packages.Total);
        Assert.Equal(package.PackageId, Assert.Single(packages.Items).PackageId);
        Assert.Empty((await store.PackagesAsync(tenant, null, 1, 1, default, "uu dai", "MONTHLY")).Items);
    }

    [Fact]
    public async Task DepartureRepairPreservesPurchasesMadeAfterRejoining()
    {
        var tenant = Guid.NewGuid();
        var company = Guid.NewGuid();
        await ProvisionTenantAsync(tenant);
        await SeedCompanyAsync(company);
        var (package, version) = await SeedPackageAsync(tenant);
        var member = await SeedMembershipAsync(tenant, company, package.PackageId);
        var leftAt = DateTimeOffset.UtcNow.AddDays(-5);
        var old = await SeedSubscriptionAsync(tenant, member.MembershipId, version.PackageVersionId,
            PackageSubscriptionStatus.PAID, leftAt.AddDays(30));
        var fresh = await SeedSubscriptionAsync(tenant, member.MembershipId, version.PackageVersionId,
            PackageSubscriptionStatus.PAID, DateTimeOffset.UtcNow);

        using var data = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>();
        var prepaid = await db.MembershipPackageSubscriptions.SingleAsync(x => x.SubscriptionId == old.SubscriptionId);
        prepaid.CreatedAt = leftAt.AddDays(-1);
        db.MembershipHistories.Add(new()
        {
            HistoryId = Guid.NewGuid(), MembershipId = member.MembershipId, OccurredAt = leftAt,
            EventType = "LEFT", FromStatus = MembershipStatus.ACTIVE, ToStatus = MembershipStatus.CANCELLED
        });
        await db.SaveChangesAsync();

        var repair = Assert.Single(new EndDepartedMembershipTerms().UpOperations.OfType<SqlOperation>());
        await db.Database.ExecuteSqlRawAsync(repair.Sql);
        await db.Entry(prepaid).ReloadAsync();
        Assert.Equal(prepaid.StartsAt, prepaid.ReplacedAt);
        var current = await db.MembershipPackageSubscriptions.SingleAsync(x => x.SubscriptionId == fresh.SubscriptionId);
        Assert.Null(current.ReplacedAt);
    }

    [Fact]
    public async Task LeavingAndRejoiningAllowsRepurchaseDespitePaidAndPrepaidHistory()
    {
        var tenant = Guid.NewGuid();
        var company = Guid.NewGuid();
        await ProvisionTenantAsync(tenant);
        await SeedCompanyAsync(company);
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>();
            db.Set<BusinessRegistration>().Add(new()
            {
                RegistrationId = Guid.NewGuid(), CompanyId = company, ApplicantAccountId = Guid.NewGuid(),
                Status = BusinessRegistrationStatus.APPROVED, CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow, Version = 1
            });
            await db.SaveChangesAsync();
        }
        var (package, version) = await SeedPackageAsync(tenant);
        var member = await SeedMembershipAsync(tenant, company, package.PackageId);
        var start = DateTimeOffset.UtcNow.AddDays(-30);
        foreach (var date in new[] { start, start.AddYears(1) })
            await SeedSubscriptionAsync(tenant, member.MembershipId, version.PackageVersionId, PackageSubscriptionStatus.PAID, date);

        var route = $"/api/companies/{company}/memberships/{member.MembershipId}";
        var owner = TestIamIdentity.RegisterBusinessOwner(company);
        AuthenticateAs(owner);
        using var left = await Client.PostAsJsonAsync($"{route}/leave", new { member.Version });
        Assert.True(left.IsSuccessStatusCode, await left.Content.ReadAsStringAsync());

        var app = await SeedApplicationAsync(tenant, company);
        AuthenticateAs(TestIamIdentity.RegisterAssociationAdmin(tenant));
        using var approved = await Client.PostAsJsonAsync(
            $"/api/association/tenants/{tenant}/membership-applications/{app.ApplicationId}/approve", new { app.Version });
        Assert.True(approved.IsSuccessStatusCode, await approved.Content.ReadAsStringAsync());

        AuthenticateAs(owner);
        using var purchase = await Client.PostAsJsonAsync($"{route}/package-subscriptions",
            new PackagePurchaseInput { PackageVersionId = version.PackageVersionId, ClientRequestId = Guid.NewGuid() });
        Assert.True(purchase.IsSuccessStatusCode, await purchase.Content.ReadAsStringAsync());
        using var data = TenantData.ForTenant(tenant);
        using var check = Factory.Services.CreateScope();
        var terms = await check.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>()
            .MembershipPackageSubscriptions.Where(x => x.MembershipId == member.MembershipId).ToListAsync();
        var history = terms.Where(x => x.Status == PackageSubscriptionStatus.PAID).OrderBy(x => x.StartsAt).ToList();
        Assert.Equal(2, history.Count);
        Assert.True(history[0].ReplacedAt > history[0].StartsAt && history[0].ReplacedAt < history[0].EndsAt);
        Assert.Equal(history[1].StartsAt, history[1].ReplacedAt);
        Assert.NotNull(Assert.Single(terms, x => x.Status == PackageSubscriptionStatus.PENDING).BillingInvoiceId);
    }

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
