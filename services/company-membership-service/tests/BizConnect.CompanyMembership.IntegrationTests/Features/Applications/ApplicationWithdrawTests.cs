using System.Net;
using System.Net.Http.Json;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using BizConnect.CompanyMembership.IntegrationTests.Common;
using BizConnect.CompanyMembership.IntegrationTests.Fixtures;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests.Features.Applications;

[Trait("Flow", "MF02")]
public sealed class ApplicationWithdrawTests(PostgreSqlFixture fixture) : CompanyMembershipTestBase(fixture)
{
    [Fact]
    public async Task WithdrawApplication_WhenSubmitted_TransitionsToWithdrawn()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var companyId = Guid.NewGuid();

        await ProvisionTenantAsync(tenantId);
        await SeedCompanyAsync(companyId);

        var application = await SeedApplicationAsync(tenantId, companyId, status: MembershipApplicationStatus.SUBMITTED);

        var token = TestIamIdentity.RegisterBusinessOwner(companyId);
        AuthenticateAs(token);

        var request = new VersionCommand
        {
            Version = application.Version
        };

        // Act
        var response = await Client.PostAsJsonAsync($"/api/membership-applications/{application.ApplicationId}/withdraw", request);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var dataScope = TenantData.ForTenant(tenantId);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>();

        var updated = await db.MembershipApplications.SingleAsync(a => a.ApplicationId == application.ApplicationId);
        Assert.Equal(MembershipApplicationStatus.WITHDRAWN, updated.Status);
        Assert.True(updated.Version > application.Version);
        Assert.NotNull(updated.ReviewedAt);
    }

    [Fact]
    public async Task DifferentCompanyOwner_CannotWithdrawApplication()
    {
        var tenant = Guid.NewGuid();
        var company = Guid.NewGuid();
        var otherCompany = Guid.NewGuid();
        await ProvisionTenantAsync(tenant);
        await SeedCompanyAsync(company);
        await SeedCompanyAsync(otherCompany);
        var application = await SeedApplicationAsync(tenant, company);
        AuthenticateAs(TestIamIdentity.RegisterBusinessOwner(otherCompany));

        using var response = await Client.PostAsJsonAsync($"/api/membership-applications/{application.ApplicationId}/withdraw",
            new VersionCommand { Version = application.Version });

        await AssertErrorAsync(response, HttpStatusCode.Forbidden, "SYSTEM_ROLE_SCOPE_REQUIRED");
        await AssertApplicationUnchangedAsync(application);
    }

    [Fact]
    public async Task StaleVersion_CannotWithdrawApplication()
    {
        var tenant = Guid.NewGuid();
        var company = Guid.NewGuid();
        await ProvisionTenantAsync(tenant);
        await SeedCompanyAsync(company);
        var application = await SeedApplicationAsync(tenant, company);
        AuthenticateAs(TestIamIdentity.RegisterBusinessOwner(company));

        using var response = await Client.PostAsJsonAsync($"/api/membership-applications/{application.ApplicationId}/withdraw",
            new VersionCommand { Version = application.Version - 1 });

        await AssertErrorAsync(response, HttpStatusCode.Conflict, "CONCURRENCY_CONFLICT");
        await AssertApplicationUnchangedAsync(application);
    }

    [Fact]
    public async Task ApprovedApplication_CannotBeWithdrawn()
    {
        var tenant = Guid.NewGuid();
        var company = Guid.NewGuid();
        await ProvisionTenantAsync(tenant);
        await SeedCompanyAsync(company);
        var application = await SeedApplicationAsync(tenant, company, MembershipApplicationStatus.APPROVED);
        AuthenticateAs(TestIamIdentity.RegisterBusinessOwner(company));

        using var response = await Client.PostAsJsonAsync($"/api/membership-applications/{application.ApplicationId}/withdraw",
            new VersionCommand { Version = application.Version });

        await AssertErrorAsync(response, HttpStatusCode.Conflict, "INVALID_APPLICATION_TRANSITION");
        await AssertApplicationUnchangedAsync(application);
    }
}
