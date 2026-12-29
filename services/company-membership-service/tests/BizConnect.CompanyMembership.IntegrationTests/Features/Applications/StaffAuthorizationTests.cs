using System.Net;
using System.Net.Http.Json;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.IntegrationTests.Common;
using BizConnect.CompanyMembership.IntegrationTests.Fixtures;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests.Features.Applications;

[Trait("Flow", "MF02")]
public sealed class StaffAuthorizationTests(PostgreSqlFixture fixture) : CompanyMembershipTestBase(fixture)
{
    [Fact]
    public async Task StaffWithoutPermission_ApprovingApplication_Returns403()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var companyId = Guid.NewGuid();

        await ProvisionTenantAsync(tenantId);
        await SeedCompanyAsync(companyId);

        var application = await SeedApplicationAsync(tenantId, companyId, status: MembershipApplicationStatus.SUBMITTED);

        // Authenticate as Staff (CUSTOM role, not SYSTEM role ASSOCIATION_ADMIN)
        var staffToken = TestIamIdentity.RegisterStaff(tenantId);
        AuthenticateAs(staffToken);

        var request = new VersionCommand
        {
            Version = application.Version
        };

        // Act
        var response = await Client.PostAsJsonAsync(
            $"/api/association/tenants/{tenantId}/membership-applications/{application.ApplicationId}/approve?tenantId={tenantId}",
            request);

        // Assert
        await AssertErrorAsync(response, HttpStatusCode.Forbidden, "SYSTEM_ROLE_SCOPE_REQUIRED");
        await AssertApplicationUnchangedAsync(application);
    }

    [Fact]
    public async Task AssociationAdmin_CannotApproveApplicationOfAnotherTenant()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var company = Guid.NewGuid();
        await ProvisionTenantAsync(tenantA);
        await ProvisionTenantAsync(tenantB);
        await SeedCompanyAsync(company);
        var application = await SeedApplicationAsync(tenantB, company);
        AuthenticateAs(TestIamIdentity.RegisterAssociationAdmin(tenantA));

        using var response = await Client.PostAsJsonAsync(
            $"/api/association/tenants/{tenantB}/membership-applications/{application.ApplicationId}/approve",
            new VersionCommand { Version = application.Version });

        await AssertErrorAsync(response, HttpStatusCode.Forbidden, "SYSTEM_ROLE_SCOPE_REQUIRED");
        await AssertApplicationUnchangedAsync(application);
    }
}
