using System.Net;
using System.Net.Http.Json;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.IntegrationTests.Common;
using BizConnect.CompanyMembership.IntegrationTests.Fixtures;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests.Features.Tenancy;

public sealed record TestMembershipItem(Guid MembershipId, Guid TenantId, Guid CompanyId, string? CompanyName);

[Trait("Flow", "MF02")]
public sealed class TenantSchemaIsolationTests(PostgreSqlFixture fixture) : CompanyMembershipTestBase(fixture)
{
    [Fact]
    public async Task ProvisionSchemaForTwoTenants_IsolatesMembershipData()
    {
        // Arrange: Provision distinct schemas t_<tenantId> for Tenant A and Tenant B
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        await ProvisionTenantAsync(tenantA);
        await ProvisionTenantAsync(tenantB);

        var companyA = Guid.NewGuid();
        var companyB = Guid.NewGuid();

        await SeedCompanyAsync(companyA, "Doanh nghiệp A");
        await SeedCompanyAsync(companyB, "Doanh nghiệp B");

        var memberA = await SeedMembershipAsync(tenantA, companyA);
        var memberB = await SeedMembershipAsync(tenantB, companyB);

        // Act 1: Tenant A Admin lists members
        var tokenA = TestIamIdentity.RegisterAssociationAdmin(tenantA);
        AuthenticateAs(tokenA);

        var responseA = await Client.GetAsync($"/api/association/tenants/{tenantA}/memberships?tenantId={tenantA}");
        Assert.Equal(HttpStatusCode.OK, responseA.StatusCode);

        var pageA = await responseA.Content.ReadFromJsonAsync<MembershipPage<TestMembershipItem>>();
        Assert.NotNull(pageA);
        Assert.Contains(pageA.Items, m => m.MembershipId == memberA.MembershipId);
        Assert.DoesNotContain(pageA.Items, m => m.MembershipId == memberB.MembershipId);

        // Act 2: Tenant B Admin lists members
        var tokenB = TestIamIdentity.RegisterAssociationAdmin(tenantB);
        AuthenticateAs(tokenB);

        var responseB = await Client.GetAsync($"/api/association/tenants/{tenantB}/memberships?tenantId={tenantB}");
        Assert.Equal(HttpStatusCode.OK, responseB.StatusCode);

        var pageB = await responseB.Content.ReadFromJsonAsync<MembershipPage<TestMembershipItem>>();
        Assert.NotNull(pageB);
        Assert.Contains(pageB.Items, m => m.MembershipId == memberB.MembershipId);
        Assert.DoesNotContain(pageB.Items, m => m.MembershipId == memberA.MembershipId);
    }

    [Fact]
    public async Task AssociationAdmin_CannotListMembersOfAnotherTenant()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var company = Guid.NewGuid();
        await ProvisionTenantAsync(tenantA);
        await ProvisionTenantAsync(tenantB);
        await SeedCompanyAsync(company);
        await SeedMembershipAsync(tenantB, company);
        AuthenticateAs(TestIamIdentity.RegisterAssociationAdmin(tenantA));

        using var response = await Client.GetAsync($"/api/association/tenants/{tenantB}/memberships");

        await AssertErrorAsync(response, HttpStatusCode.Forbidden, "SYSTEM_ROLE_SCOPE_REQUIRED");
    }
}
