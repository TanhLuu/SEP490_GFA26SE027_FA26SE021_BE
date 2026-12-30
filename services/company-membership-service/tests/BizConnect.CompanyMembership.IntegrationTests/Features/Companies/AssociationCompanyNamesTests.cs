using System.Net;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.IntegrationTests.Common;
using BizConnect.CompanyMembership.IntegrationTests.Fixtures;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests.Features.Companies;

/// <summary>Who may turn company ids into names: the admin and the staff whose lists show a company.</summary>
public sealed class AssociationCompanyNamesTests(PostgreSqlFixture fixture) : MembershipJourneyTestBase(fixture)
{
    [Theory]
    [InlineData("TENANT_SUPPORT_READ")]
    [InlineData("BILLING_INVOICE_READ")]
    public async Task StaffWhoReadAListOfCompanies_SeeTheirNames(string permission)
    {
        var tenant = Guid.NewGuid();
        var company = await SeedVerifiedCompanyAsync();
        await ProvisionTenantAsync(tenant);
        AsStaff(tenant, permission);

        var names = await ReadAsync(await Client.GetAsync(Path(tenant, company)));

        var name = Assert.Single(names.EnumerateArray());
        Assert.Equal(company, name.GetProperty("companyId").GetGuid());
        Assert.False(string.IsNullOrWhiteSpace(name.GetProperty("displayName").GetString()));
    }

    [Fact]
    public async Task StaffWithoutSuchAList_AreRefused()
    {
        var tenant = Guid.NewGuid();
        var company = await SeedVerifiedCompanyAsync();
        AsStaff(tenant, "COMMUNITY_EVENT_READ");

        await AssertErrorAsync(await Client.GetAsync(Path(tenant, company)), HttpStatusCode.Forbidden, "COMPANY_NAME_READER_REQUIRED");
    }

    [Fact]
    public async Task SupportStaffOfAnotherAssociation_AreRefused()
    {
        var company = await SeedVerifiedCompanyAsync();
        AsStaff(Guid.NewGuid(), "TENANT_SUPPORT_READ");

        await AssertErrorAsync(await Client.GetAsync(Path(Guid.NewGuid(), company)), HttpStatusCode.Forbidden, "COMPANY_NAME_READER_REQUIRED");
    }

    private void AsStaff(Guid tenant, string permission) => As(TestIamIdentity.Register(new VerifiedAccount(Guid.NewGuid(), true),
        (type, id) => type == "TENANT" && id == tenant
            ? new IamScope(type, id, [new IamRole("CHAM_SOC", "CUSTOM")], [permission])
            : new IamScope(type, id, [])));

    private static string Path(Guid tenant, Guid company) => $"/api/association/tenants/{tenant}/company-names?companyIds={company}";
}
