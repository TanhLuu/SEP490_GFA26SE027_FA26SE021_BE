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

public sealed class ApplicationWithdrawTests(PostgreSqlFixture fixture) : CompanyMembershipTestBase(fixture)
{
    [Fact]
    public async Task WithdrawApplication_RejectsStaleVersionThenAcceptsCurrentVersion()
    {
        var (tenantId, companyId) = await SeedTenantCompanyAsync();
        var application = await SeedApplicationAsync(tenantId, companyId, MembershipApplicationStatus.SUBMITTED);
        using var stale = await WithdrawAsync(companyId, application, application.Version - 1);
        await AssertErrorAsync(stale, HttpStatusCode.Conflict, "CONCURRENCY_CONFLICT");
        await AssertApplicationUnchangedAsync(application);

        using var response = await WithdrawAsync(companyId, application);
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
        var (tenant, company) = await SeedTenantCompanyAsync();
        var otherCompany = Guid.NewGuid();
        await SeedCompanyAsync(otherCompany);
        var application = await SeedApplicationAsync(tenant, company);
        using var response = await WithdrawAsync(otherCompany, application);

        await AssertErrorAsync(response, HttpStatusCode.Forbidden, "SYSTEM_ROLE_SCOPE_REQUIRED");
        await AssertApplicationUnchangedAsync(application);
    }


    [Fact]
    public async Task ApprovedApplication_CannotBeWithdrawn()
    {
        var (tenant, company) = await SeedTenantCompanyAsync();
        var application = await SeedApplicationAsync(tenant, company, MembershipApplicationStatus.APPROVED);
        using var response = await WithdrawAsync(company, application);

        await AssertErrorAsync(response, HttpStatusCode.Conflict, "INVALID_APPLICATION_TRANSITION");
        await AssertApplicationUnchangedAsync(application);
    }

    private Task<HttpResponseMessage> WithdrawAsync(Guid company, MembershipApplication application, long? version = null)
    {
        AuthenticateAs(TestIamIdentity.RegisterBusinessOwner(company));
        return Client.PostAsJsonAsync($"/api/membership-applications/{application.ApplicationId}/withdraw",
            new VersionCommand { Version = version ?? application.Version });
    }
}
