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
    public async Task Database_rejects_removed_support_states()
    {
        using var isolated=new PostgreSqlTestDatabase(createFromModel:true);
        await using var db=new PlatformTenantDbContext(new DbContextOptionsBuilder<PlatformTenantDbContext>().UseNpgsql(isolated.ConnectionString).Options);
        var request=SupportRequest.CreateForCompany(Guid.NewGuid(),Guid.NewGuid(),"Question","Details",DateTimeOffset.UtcNow);
        db.SupportRequests.Add(request); await db.SaveChangesAsync();
        var failure=await Assert.ThrowsAsync<PostgresException>(()=>db.Database.ExecuteSqlInterpolatedAsync($"UPDATE support_requests SET status={"CLOSED"} WHERE support_request_id={request.SupportRequestId}"));
        Assert.Equal(PostgresErrorCodes.CheckViolation,failure.SqlState);
    }

    [PostgreSqlFact]
    public async Task Queue_filters_before_pagination_and_keeps_private_association_requests_out()
    {
        using var isolated = new PostgreSqlTestDatabase(createFromModel: true);
        await using var db = new PlatformTenantDbContext(new DbContextOptionsBuilder<PlatformTenantDbContext>().UseNpgsql(isolated.ConnectionString).Options);
        var company = Guid.NewGuid(); var owner = Guid.NewGuid(); var now = DateTimeOffset.UtcNow;
        for (var index = 0; index < 25; index++) db.SupportRequests.Add(SupportRequest.CreateForCompany(company, owner, "Other " + index, "Details", now.AddMinutes(index)));
        db.SupportRequests.Add(SupportRequest.CreateForCompany(company, owner, "Find this company", "Details", now.AddDays(-1)));
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "PRIVATE", "Private association", owner, now);
        db.Tenants.Add(tenant);
        db.SupportRequests.Add(SupportRequest.CreateForCompany(company, owner, "Find this private request", "Details", now, tenant.TenantId));
        await db.SaveChangesAsync();
        var query = new PlatformListQueries(db);
        var filtered = await query.GetSupportRequestsAsync(null, 1, 20, default, new(Search: "find", Channel: SupportChannel.BUSINESS_TO_SA));
        Assert.Equal(1, filtered.TotalCount); Assert.Equal("Find this company", Assert.Single(filtered.Items).Subject);
        Assert.Equal(26, (await query.GetSupportRequestsAsync(null, 1, 20, default)).TotalCount);
    }
}
