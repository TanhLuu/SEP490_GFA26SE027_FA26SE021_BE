using System.Net;
using System.Net.Http.Json;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.IntegrationTests.Common;
using BizConnect.CompanyMembership.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests.Features.MembershipPackages;

[Trait("Flow", "MF01")]
public sealed class MembershipPackageCatalogTests(PostgreSqlFixture fixture) : MembershipJourneyTestBase(fixture)
{
    [Fact]
    public async Task AssociationAdmin_OpensAPlanForSale_AndANewPriceOnlyAffectsLaterPurchases()
    {
        var tenant = Guid.NewGuid();
        await ProvisionTenantAsync(tenant);
        var route = $"/api/association/tenants/{tenant}/membership-packages";
        AsAdmin(tenant);
        var created = await PostAsync(route, Plan(500_000));
        var id = created.GetProperty("packageId").GetGuid();
        await ReadAsync(await Client.PutAsJsonAsync($"{route}/{id}", Plan(650_000)));

        var versions = await ReadAsync(tenant, db => db.MembershipPackageVersions.AsNoTracking().OrderBy(x => x.Version).ToListAsync());
        Assert.Equal([500_000m, 650_000m], versions.Select(x => x.Price));
        var package = await ReadAsync(tenant, db => db.MembershipPackages.AsNoTracking().SingleAsync());
        Assert.Equal((ActiveStatus.ACTIVE, (Guid?)versions[1].PackageVersionId), (package.Status, package.CurrentVersionId));
    }

    [Fact]
    public async Task PlanTakenOffSale_CannotBeBought()
    {
        var tenant = Guid.NewGuid();
        await ProvisionTenantAsync(tenant);
        var company = await SeedVerifiedCompanyAsync();
        var (package, version) = await SeedPackageAsync(tenant);
        var membership = await JoinAsync(tenant, company);
        AsAdmin(tenant);
        await PostAsync($"/api/association/tenants/{tenant}/membership-packages/{package.PackageId}/deactivate");

        AsOwner(company);
        using var refused = await Client.PostAsJsonAsync($"/api/companies/{company}/memberships/{membership}/package-subscriptions",
            new { packageVersionId = version.PackageVersionId, clientRequestId = Guid.NewGuid() });
        await AssertErrorAsync(refused, HttpStatusCode.Conflict, "PACKAGE_OFFER_NOT_AVAILABLE");
    }

    private static object Plan(decimal price) => new
    {
        code = "STANDARD", name = "Gói Tiêu chuẩn", description = "Dành cho hội viên mới", price, billingCycle = "YEARLY",
        aiQuestionsPerMonth = 20, connectionRequestsPerMonth = 10, meetingRequestsPerMonth = 5, maxOpenBusinessNeeds = 3
    };
}
