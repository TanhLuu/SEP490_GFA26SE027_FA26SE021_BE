using BizConnect.CompanyMembership.Application.Features.Insights;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using BizConnect.CompanyMembership.IntegrationTests.Common;
using BizConnect.CompanyMembership.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests.Features.Insights;

[Trait("Flow", "MF06")]
public sealed class EngagementRosterTests(PostgreSqlFixture fixture) : CompanyMembershipTestBase(fixture)
{
    [Theory]
    [InlineData("An Việt", "An Việt")]
    [InlineData(" ", "Công ty An Việt")]
    public async Task TenantRosterIncludesTheCurrentCompanyName(string displayName, string expected)
    {
        var tenant = Guid.NewGuid();
        await ProvisionTenantAsync(tenant);
        var company = await SeedCompanyAsync(Guid.NewGuid(), "Công ty An Việt");
        var (package, version) = await SeedPackageAsync(tenant);
        var member = await SeedMembershipAsync(tenant, company.CompanyId, package.PackageId);
        await SeedSubscriptionAsync(tenant, member.MembershipId, version.PackageVersionId,
            PackageSubscriptionStatus.PAID, DateTimeOffset.UtcNow.AddDays(-1));

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>();
        await db.Companies.Where(c => c.CompanyId == company.CompanyId)
            .ExecuteUpdateAsync(set => set.SetProperty(c => c.DisplayName, displayName));
        var reader = scope.ServiceProvider.GetRequiredService<IEngagementMemberReader>();
        var page = await reader.ActiveAsync(tenant, null, 20, default);

        Assert.Equal(new EngagementMember(tenant, company.CompanyId, member.MembershipId, expected), Assert.Single(page.Items));
    }
}
