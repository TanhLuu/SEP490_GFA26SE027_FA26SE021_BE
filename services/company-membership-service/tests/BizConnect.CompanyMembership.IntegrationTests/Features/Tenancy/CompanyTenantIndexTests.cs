using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Features.B2B;
using BizConnect.CompanyMembership.Application.Features.Companies;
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

namespace BizConnect.CompanyMembership.IntegrationTests.Features.Tenancy;

/// <summary>A company's reads open only the schemas of its own associations. Another association's schema is dropped
/// while it is still registered, so any read that opens it fails.</summary>
public sealed class CompanyTenantIndexTests(PostgreSqlFixture fixture) : CompanyMembershipTestBase(fixture)
{
    private readonly Guid first = Guid.NewGuid(), second = Guid.NewGuid(), unrelated = Guid.NewGuid();
    private readonly Guid company = Guid.NewGuid(), stranger = Guid.NewGuid();

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        foreach (var tenant in new[] { first, second, unrelated }) await ProvisionTenantAsync(tenant);
        await SeedCompanyAsync(company, "Doanh nghiệp A");
        await SeedCompanyAsync(stranger, "Doanh nghiệp B");
    }

    [Fact]
    public async Task ACompanyReadsOnlyItsOwnAssociations()
    {
        var (package, version) = await SeedPackageAsync(first);
        var member = await SeedMembershipAsync(first, company, package.PackageId);
        await SeedSubscriptionAsync(first, member.MembershipId, version.PackageVersionId, PackageSubscriptionStatus.PAID, DateTimeOffset.UtcNow.AddDays(-1));
        await SeedApplicationAsync(second, company);
        await SeedMembershipAsync(unrelated, stranger);
        await BreakAsync(unrelated);
        AuthenticateAs(TestIamIdentity.RegisterBusinessOwner(company));

        var memberships = await Client.GetFromJsonAsync<JsonElement>($"/api/companies/{company}/memberships?page=1&pageSize=100");
        var applications = await Client.GetFromJsonAsync<JsonElement>($"/api/companies/{company}/membership-applications?page=1&pageSize=100");
        using var relationships = await Client.GetAsync($"/api/companies/{company}/association-relationships");
        using var invitations = await Client.GetAsync($"/api/companies/{company}/membership-invitations?page=1&pageSize=20");
        using var single = await Client.GetAsync($"/api/companies/{company}/memberships/{member.MembershipId}");

        var item = Assert.Single(memberships.GetProperty("items").EnumerateArray());
        Assert.Equal(member.MembershipId, item.GetProperty("membershipId").GetGuid());
        Assert.Equal(package.Name, item.GetProperty("packageName").GetString());
        Assert.Equal(1, applications.GetProperty("total").GetInt32());
        foreach (var response in new[] { relationships, invitations, single }) response.EnsureSuccessStatusCode();
        // The control: a read that names no company still needs every association.
        await Assert.ThrowsAnyAsync<Exception>(() => InScopeAsync<ICompanyDataStore, object>(async store => await store.ListAsync<Membership>(x => x.CreatedAt != default, default)));
    }

    [Fact]
    public async Task TheDirectoryOfOneAssociationListsItsCompaniesWithAllTheirMemberships()
    {
        await SeedMembershipAsync(first, company);
        await SeedMembershipAsync(second, company, status: MembershipStatus.SUSPENDED);
        await SeedMembershipAsync(second, stranger);
        await BreakAsync(unrelated);

        var page = await PageAsync(first, null);
        var both = await PageAsync(second, null);
        var rest = await PageAsync(second, both.Companies[0].CompanyId);

        Assert.Equal(company, Assert.Single(page.Companies).CompanyId);
        Assert.Equal(new[] { first, second }.Order(), page.Memberships.Select(x => x.TenantId).Order());
        Assert.Equal(2, both.Companies.Count);
        Assert.Equal(both.Companies[1].CompanyId, Assert.Single(rest.Companies).CompanyId);
        Assert.Empty((await PageAsync(first, company)).Companies);
    }

    [Fact]
    public async Task ThePlatformCompanyListCountsOnlyWhereTheCompaniesAre()
    {
        await InScopeAsync<CompanyMembershipDbContext, int>(db => db.Companies.ExecuteUpdateAsync(set => set.SetProperty(x => x.VerifiedAt, DateTimeOffset.UtcNow)));
        await SeedMembershipAsync(first, company);
        await SeedMembershipAsync(second, company);
        await BreakAsync(unrelated);

        var page = await InScopeAsync<ICompanyDirectoryStore, AdminCompanyPage>(store => store.VerifiedCompaniesAsync(null, null, 1, 20, default));

        Assert.Equal(2, page.Items.Single(x => x.CompanyId == company).ActiveMemberships);
        Assert.Equal(0, page.Items.Single(x => x.CompanyId == stranger).ActiveMemberships);
    }

    /// <summary>A schema made before the index: its history lacks the migration and its rows are not listed.</summary>
    [Fact]
    public async Task UpgradingAnAssociationListsTheRowsItAlreadyHad()
    {
        await SqlAsync(first, CompanyTenants.Index.DetachSql(CompanyTenants.Tables)
            + $"DELETE FROM {TenantSchemaNames.Quote(TenantSchemaNames.For(first))}.\"__EFMigrationsHistory\" WHERE \"MigrationId\" = '20261230010010_IndexCompanyTenants';");
        await SeedMembershipAsync(first, company);
        Assert.Empty(await TenantsAsync(company));

        await ProvisionTenantAsync(first);
        await SeedMembershipAsync(first, stranger);

        Assert.Equal([first], await TenantsAsync(company));
        Assert.Equal([first], await TenantsAsync(stranger));
    }

    private Task<IReadOnlyList<Guid>> TenantsAsync(Guid id) =>
        InScopeAsync<TenantFanOut, IReadOnlyList<Guid>>(x => x.ReadyTenantsAsync(CompanyTenants.Index, [id], default));

    private Task<B2BSnapshotBatch> PageAsync(Guid tenant, Guid? after) =>
        InScopeAsync<IB2BSnapshotStore, B2BSnapshotBatch>(x => x.ReadAsync(null, after, 100, batch => batch, default, tenant));

    private async Task BreakAsync(Guid tenant) =>
        await SqlAsync(null, $"DROP SCHEMA {TenantSchemaNames.Quote(TenantSchemaNames.For(tenant))} CASCADE");

    private async Task SqlAsync(Guid? tenant, string sql)
    {
        using var data = tenant is { } id ? TenantData.ForTenant(id) : TenantData.ForSystem();
        await InScopeAsync<CompanyMembershipDbContext, int>(db => db.Database.ExecuteSqlRawAsync(sql));
    }

    private async Task<TResult> InScopeAsync<TService, TResult>(Func<TService, Task<TResult>> use) where TService : notnull
    {
        using var scope = Factory.Services.CreateScope();
        return await use(scope.ServiceProvider.GetRequiredService<TService>());
    }
}
