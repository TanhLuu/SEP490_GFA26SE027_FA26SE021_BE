using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;
using BizConnect.CompanyMembership.IntegrationTests.Common;
using BizConnect.CompanyMembership.IntegrationTests.Fixtures;
using BizConnect.Tenancy;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests.Features.B2B;

[Trait("Flow", "MF03")]
public sealed class B2BSnapshotTests(PostgreSqlFixture fixture) : CompanyMembershipTestBase(fixture)
{
    [Fact]
    public async Task RejoinedMemberSnapshotIncludesMostRecentDeparture()
    {
        var tenant = Guid.NewGuid();
        var company = Guid.NewGuid();
        await ProvisionTenantAsync(tenant);
        await SeedCompanyAsync(company);
        var (package, _) = await SeedPackageAsync(tenant);
        var member = await SeedMembershipAsync(tenant, company, package.PackageId);
        using var data = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>();
        var last = new DateTimeOffset(DateTime.UtcNow.Date.AddDays(-1));
        foreach (var at in new[] { last, last.AddDays(-7) })
            db.MembershipHistories.Add(new()
            {
                HistoryId = Guid.NewGuid(), MembershipId = member.MembershipId, OccurredAt = at,
                EventType = "LEFT", FromStatus = MembershipStatus.ACTIVE, ToStatus = MembershipStatus.CANCELLED
            });
        await db.SaveChangesAsync();

        var snapshot = await new B2BSnapshotStore(db).ReadAsync(company, null, null, x => x, default);
        Assert.Equal(MembershipStatus.ACTIVE, Assert.Single(snapshot.Memberships).Status);
        Assert.Equal(last, snapshot.LastCancellations![member.MembershipId]);
    }
}
