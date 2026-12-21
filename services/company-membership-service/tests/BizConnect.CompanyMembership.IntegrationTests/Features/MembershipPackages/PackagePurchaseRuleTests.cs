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

public sealed class PackagePurchaseRuleTests(PostgreSqlFixture fixture) : CompanyMembershipTestBase(fixture)
{
    [Fact]
    public async Task LeavingAndRejoiningAllowsRepurchaseDespitePaidAndPrepaidHistory()
    {
        var (tenant, company) = await SeedTenantCompanyAsync();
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
    public Task PurchasePackage_WhenPendingPurchaseExists_Returns409PendingPurchaseExists() =>
        AssertPurchaseConflictAsync(PackageSubscriptionStatus.PENDING, "PENDING_PACKAGE_PURCHASE_EXISTS");

    [Fact]
    public Task PurchasePackage_WhenPrepaidTermAlreadyExists_Returns409ScheduledPackagePurchaseExists() =>
        AssertPurchaseConflictAsync(PackageSubscriptionStatus.PAID, "SCHEDULED_PACKAGE_PURCHASE_EXISTS",
            startsAt: DateTimeOffset.UtcNow.AddMonths(1));

    private async Task AssertPurchaseConflictAsync(PackageSubscriptionStatus status, string code, DateTimeOffset? startsAt = null)
    {
        var (tenant, company, membership, version) = await SeedPackageMemberAsync();
        await SeedSubscriptionAsync(tenant, membership.MembershipId, version.PackageVersionId, status, startsAt);
        AuthenticateAs(TestIamIdentity.RegisterBusinessOwner(company));

        using var response = await Client.PostAsJsonAsync(
            $"/api/companies/{company}/memberships/{membership.MembershipId}/package-subscriptions",
            new PackagePurchaseInput { PackageVersionId = version.PackageVersionId, ClientRequestId = Guid.NewGuid() });

        await AssertErrorAsync(response, HttpStatusCode.Conflict, code);
        await AssertNoAdditionalPurchaseAsync(tenant, membership.MembershipId);
    }

    [Fact]
    public async Task PurchasePackage_ReplayedRequest_ReusesPendingPurchaseAndInvoice()
    {
        var (tenant, company, membership, version) = await SeedPackageMemberAsync();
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

    private async Task<(Guid Tenant, Guid Company, Membership Member, MembershipPackageVersion Version)> SeedPackageMemberAsync()
    {
        var (tenant, company) = await SeedTenantCompanyAsync();
        var (package, version) = await SeedPackageAsync(tenant);
        var member = await SeedMembershipAsync(tenant, company, package.PackageId);
        return (tenant, company, member, version);
    }
}
