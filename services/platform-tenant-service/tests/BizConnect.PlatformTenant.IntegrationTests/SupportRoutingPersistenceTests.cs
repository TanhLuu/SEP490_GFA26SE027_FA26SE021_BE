using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Support;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Collection("PostgreSql verification")]
public sealed class SupportRoutingPersistenceTests
{
    [PostgreSqlFact]
    public async Task Migration_keeps_legacy_body_recipient_and_history_without_giving_SA_membership_access()
    {
        using var isolated = new PostgreSqlTestDatabase("20261024110000_RemoveSubscriptionEndCancellation");
        var schema = new NpgsqlConnectionStringBuilder(isolated.ConnectionString).SearchPath;
        await using var db = new PlatformTenantDbContext(new DbContextOptionsBuilder<PlatformTenantDbContext>()
            .UseNpgsql(isolated.ConnectionString, options => options.MigrationsHistoryTable("__EFMigrationsHistory", schema)).Options);
        var id = Guid.NewGuid(); var company = Guid.NewGuid(); var account = Guid.NewGuid(); var now = DateTimeOffset.UtcNow;
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO support_requests (support_request_id,requester_company_id,requester_account_id,category,subject,description,status,created_at,version) VALUES ({id},{company},{account},{"Gia hạn hội viên"},{"Question"},{"Original details"},{"OPEN"},{now},{3L})");
        await db.GetService<IMigrator>().MigrateAsync();
        var migrated = await db.SupportRequests.AsNoTracking().SingleAsync(x => x.SupportRequestId == id);
        Assert.Equal(SupportCategory.PLATFORM_OTHER, migrated.Category);
        Assert.StartsWith("Original details", migrated.Description); Assert.Contains("Gia hạn hội viên", migrated.Description);
        Assert.Equal(company, migrated.RequesterCompanyId); Assert.Null(migrated.RecipientTenantId);
        Assert.Null(migrated.RelatedObjectId); Assert.Equal(3, migrated.Version); Assert.Equal(SupportRequestStatus.OPEN, migrated.Status);
        var failure = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"UPDATE support_requests SET category = {"MEMBERSHIP_RENEWAL"} WHERE support_request_id = {id}"));
        Assert.Equal(PostgresErrorCodes.CheckViolation, failure.SqlState);
    }

    [PostgreSqlFact]
    public async Task Queue_filters_before_pagination_and_keeps_private_association_requests_out()
    {
        using var isolated = new PostgreSqlTestDatabase(createFromModel: true);
        await using var db = new PlatformTenantDbContext(new DbContextOptionsBuilder<PlatformTenantDbContext>().UseNpgsql(isolated.ConnectionString).Options);
        var company = Guid.NewGuid(); var owner = Guid.NewGuid(); var now = DateTimeOffset.UtcNow;
        for (var index = 0; index < 25; index++) db.SupportRequests.Add(SupportRequest.CreateForCompany(company, owner, "PLATFORM_OTHER", "Other " + index, "Details", now.AddMinutes(index)));
        db.SupportRequests.Add(SupportRequest.CreateForCompany(company, owner, "COMPANY_PROFILE", "Find this company", "Details", now.AddDays(-1), relatedObjectId: company));
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "PRIVATE", "Private association", owner, now);
        db.Tenants.Add(tenant);
        db.SupportRequests.Add(SupportRequest.CreateForCompany(company, owner, "MEMBERSHIP_RENEWAL", "Find this private request", "Details", now, tenant.TenantId));
        await db.SaveChangesAsync();
        var query = new PlatformListQueries(db);
        var filtered = await query.GetSupportRequestsAsync(null, 1, 20, default, new(Category: "COMPANY_PROFILE", Search: "find", Channel: SupportChannel.BUSINESS_TO_SA));
        Assert.Equal(1, filtered.TotalCount); Assert.Equal("Find this company", Assert.Single(filtered.Items).Subject);
        Assert.Equal("Hồ sơ doanh nghiệp trên BizConnect", filtered.Items.Single().CategoryLabel);
        Assert.Equal(26, (await query.GetSupportRequestsAsync(null, 1, 20, default)).TotalCount);
    }
}
