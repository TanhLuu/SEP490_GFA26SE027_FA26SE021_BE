using System.Net.Http.Headers;
using System.Net;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using BizConnect.CompanyMembership.IntegrationTests.Fixtures;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests.Common;

[Collection(CompanyMembershipTestCollection.Name)]
public abstract class CompanyMembershipTestBase : IAsyncLifetime
{
    protected CompanyMembershipWebApplicationFactory Factory { get; }
    protected HttpClient Client { get; }

    protected CompanyMembershipTestBase(PostgreSqlFixture fixture)
    {
        Factory = new CompanyMembershipWebApplicationFactory(fixture);
        Client = Factory.CreateClient();
    }

    public virtual async Task InitializeAsync()
    {
        await ResetDatabaseAsync();
    }

    public virtual Task DisposeAsync()
    {
        Client.Dispose();
        Factory.Dispose();
        return Task.CompletedTask;
    }

    protected async Task ResetDatabaseAsync()
    {
        TestIamIdentity.Clear();
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>();
        var registry = scope.ServiceProvider.GetRequiredService<TenantSchemaRegistry>();

        var tenants = await registry.ReadyTenantsAsync(CancellationToken.None);
        foreach (var tenant in tenants)
        {
            var schemaName = TenantSchemaNames.For(tenant);
            await db.Database.OpenConnectionAsync();
            try
            {
                await using var command = db.Database.GetDbConnection().CreateCommand();
                command.CommandText = "DROP SCHEMA IF EXISTS " + TenantSchemaNames.Quote(schemaName) + " CASCADE;";
                await command.ExecuteNonQueryAsync();
            }
            finally
            {
                await db.Database.CloseConnectionAsync();
            }
        }

        await db.Database.ExecuteSqlRawAsync("""
            SELECT set_config('app.tenant_scope', 'system', false);
            ALTER TABLE public."CompanyProfileChange" DISABLE TRIGGER ALL;
            DELETE FROM public.membership_tenant_schemas;
            TRUNCATE TABLE public."Company", public."BusinessRegistration", public."CompanyVerificationCase", public."CompanyProfileChange", public."InboxMessage", public."OutboxMessage" CASCADE;
            ALTER TABLE public."CompanyProfileChange" ENABLE TRIGGER ALL;
        """);
    }

    protected async Task<(Guid Tenant, Guid Company)> SeedTenantCompanyAsync()
    {
        var tenant = Guid.NewGuid();
        var company = Guid.NewGuid();
        await ProvisionTenantAsync(tenant);
        await SeedCompanyAsync(company);
        return (tenant, company);
    }

    protected async Task ProvisionTenantAsync(Guid tenantId)
    {
        using var scope = Factory.Services.CreateScope();
        var provisioner = scope.ServiceProvider.GetRequiredService<TenantSchemaProvisioner>();
        await provisioner.EnsureAsync(tenantId, CancellationToken.None);
    }

    protected void AuthenticateAs(string token)
    {
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    protected static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(code, body.RootElement.GetProperty("code").GetString());
    }

    protected async Task AssertApplicationUnchangedAsync(MembershipApplication application)
    {
        using var dataScope = TenantData.ForTenant(application.TenantId);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>();
        var saved = await db.MembershipApplications.SingleAsync(x => x.ApplicationId == application.ApplicationId);
        Assert.Equal(application.Status, saved.Status);
        Assert.Equal(application.Version, saved.Version);
        Assert.Equal(application.ReviewedAt, saved.ReviewedAt);
        Assert.Empty(await db.Memberships.ToListAsync());
        Assert.Empty(await db.OutboxMessages.ToListAsync());
        Assert.Equal(0, Factory.BillingClient.CreateCalls);
    }

    protected async Task<Company> SeedCompanyAsync(Guid companyId, string name = "Công ty TNHH Mẫu", CompanyStatus status = CompanyStatus.ACTIVE)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>();
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.tenant_scope', 'system', false);");

        var now = DateTimeOffset.UtcNow;
        var company = new Company
        {
            CompanyId = companyId,
            TaxId = "01" + Random.Shared.Next(10000000, 99999999),
            LegalName = name,
            DisplayName = name,
            Status = status,
            CreatedAt = now,
            UpdatedAt = now,
            Version = 1
        };

        db.Companies.Add(company);
        await db.SaveChangesAsync();
        return company;
    }

    protected async Task<(MembershipPackage Package, MembershipPackageVersion Version)> SeedPackageAsync(Guid tenantId, decimal price = 500000m)
    {
        using var dataScope = TenantData.ForTenant(tenantId);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>();

        var now = DateTimeOffset.UtcNow;
        var packageId = Guid.NewGuid();
        var versionId = Guid.NewGuid();

        var package = new MembershipPackage
        {
            PackageId = packageId,
            TenantId = tenantId,
            Code = "PKG-" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(),
            Name = "Gói Hội Viên Chuẩn",
            Price = price,
            BillingCycle = "YEARLY",
            CurrentVersion = 1,
            CurrentVersionId = versionId,
            Status = ActiveStatus.ACTIVE,
            CreatedAt = now,
            UpdatedAt = now
        };

        var version = new MembershipPackageVersion
        {
            PackageVersionId = versionId,
            PackageId = packageId,
            Version = 1,
            Name = "Gói Hội Viên Chuẩn v1",
            Price = price,
            BillingCycle = "YEARLY",
            CreatedAt = now
        };

        db.MembershipPackages.Add(package);
        db.MembershipPackageVersions.Add(version);
        await db.SaveChangesAsync();

        return (package, version);
    }

    protected async Task<Membership> SeedMembershipAsync(
        Guid tenantId,
        Guid companyId,
        Guid? packageId = null,
        MembershipStatus status = MembershipStatus.ACTIVE)
    {
        using var dataScope = TenantData.ForTenant(tenantId);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>();

        var now = DateTimeOffset.UtcNow;
        var membership = new Membership
        {
            MembershipId = Guid.NewGuid(),
            TenantId = tenantId,
            CompanyId = companyId,
            PackageId = packageId,
            SourceType = MembershipSourceType.APPLICATION,
            SourceId = Guid.NewGuid(),
            Status = status,
            StartsAt = now.AddDays(-30),
            EndsAt = now.AddDays(335),
            ActivatedAt = now.AddDays(-30),
            CreatedAt = now.AddDays(-30),
            UpdatedAt = now,
            Version = 1
        };

        db.Memberships.Add(membership);
        await db.SaveChangesAsync();
        return membership;
    }

    protected async Task<MembershipPackageSubscription> SeedSubscriptionAsync(
        Guid tenantId,
        Guid membershipId,
        Guid packageVersionId,
        PackageSubscriptionStatus status,
        DateTimeOffset? startsAt = null,
        DateTimeOffset? dueAt = null)
    {
        using var dataScope = TenantData.ForTenant(tenantId);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>();

        var now = DateTimeOffset.UtcNow;
        var subscription = new MembershipPackageSubscription
        {
            SubscriptionId = Guid.NewGuid(),
            MembershipId = membershipId,
            PackageVersionId = packageVersionId,
            ClientRequestId = Guid.NewGuid(),
            Status = status,
            DueAt = dueAt ?? now.AddDays(3),
            StartsAt = startsAt,
            EndsAt = startsAt?.AddYears(1),
            CreatedAt = now,
            Operation = MembershipPackageOperation.PURCHASE
        };

        db.MembershipPackageSubscriptions.Add(subscription);
        await db.SaveChangesAsync();
        return subscription;
    }

    protected async Task<MembershipApplication> SeedApplicationAsync(
        Guid tenantId,
        Guid companyId,
        MembershipApplicationStatus status = MembershipApplicationStatus.SUBMITTED,
        Guid? submittedBy = null)
    {
        using var dataScope = TenantData.ForTenant(tenantId);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>();

        var now = DateTimeOffset.UtcNow;
        var app = new MembershipApplication
        {
            ApplicationId = Guid.NewGuid(),
            TenantId = tenantId,
            CompanyId = companyId,
            Status = status,
            SubmittedByAccountId = submittedBy ?? Guid.NewGuid(),
            SubmittedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
            Version = 1
        };

        db.MembershipApplications.Add(app);
        await db.SaveChangesAsync();
        return app;
    }
}
