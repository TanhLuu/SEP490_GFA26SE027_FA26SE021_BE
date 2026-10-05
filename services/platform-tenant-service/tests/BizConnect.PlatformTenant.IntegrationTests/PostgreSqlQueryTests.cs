using System.Collections.Concurrent;
using System.Data.Common;
using System.Net;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Trait("Category", "PostgreSql")]
[Collection("PostgreSql verification")]
public sealed class PostgreSqlQueryTests(ITestOutputHelper output)
{
    [PostgreSqlFact]
    public async Task Jsonb_EfRoundtrip_PreservesVersionedSemanticPayload()
    {
        using var provider = new PostgreSqlTestScope();
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        const string payload = "{\n \"version\":2, \"nested\":{\"enabled\":true}, \"items\":[1,2], \"label\":\"PG verification\" }";
        var now = DateTimeOffset.UtcNow;
        var id = Guid.NewGuid();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            Assert.True(db.Database.IsNpgsql());
            db.InboxMessages.Add(InboxMessage.Receive(id, "test.v2.Verification", "Test", null, null, 2, payload, now, now));
            db.OutboxMessages.Add(OutboxMessage.Create(id, "test.v2.Verification", null, null, 2, payload, now));
            await db.SaveChangesAsync();
        }
        await using var fresh = factory.Services.CreateAsyncScope();
        var read = fresh.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        var inbox = await read.InboxMessages.AsNoTracking().SingleAsync();
        var outbox = await read.OutboxMessages.AsNoTracking().SingleAsync();
        Assert.Equal(2, inbox.PayloadVersion);
        Assert.Equal(2, outbox.PayloadVersion);
        foreach (var persisted in new[] { inbox.Payload, outbox.Payload })
        {
            using var json = JsonDocument.Parse(persisted);
            Assert.Equal(2, json.RootElement.GetProperty("version").GetInt32());
            Assert.True(json.RootElement.GetProperty("nested").GetProperty("enabled").GetBoolean());
            Assert.Equal(new[] { 1, 2 }, json.RootElement.GetProperty("items").EnumerateArray().Select(v => v.GetInt32()));
            Assert.Equal("PG verification", json.RootElement.GetProperty("label").GetString());
        }
    }

    [PostgreSqlFact]
    public async Task Outbox_TwoIndependentClaimsAreExclusive()
    {
        using var provider = new PostgreSqlTestScope();
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        var now = DateTimeOffset.UtcNow;
        var message = AssociationAdminAccessRequest.Create(IntegrationEventTypes.AssociationAdminAccessPreparationRequested, Guid.NewGuid(), Guid.NewGuid(), now);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            db.OutboxMessages.Add(message);
            await db.SaveChangesAsync();
        }
        async Task<IReadOnlyList<OutboxMessage>> Read()
        {
            await using var scope = factory.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<IOutboxMessageRepository>().ClaimDueAsync(now, 20, 8, TimeSpan.FromSeconds(30), default);
        }
        var reads = await Task.WhenAll(Read(), Read());
        Assert.Equal(message.EventId, Assert.Single(reads.SelectMany(messages => messages)).EventId);
        Assert.Empty(reads[0].Select(m => m.EventId).Intersect(reads[1].Select(m => m.EventId)));
        output.WriteLine("EXCLUSIVE_CLAIM_PASS: one EventId, one owner; downstream idempotency remains required.");
    }

    [PostgreSqlFact]
    public async Task GeneratedSql_PagesServerSide_AndRecordsUnpagedPlanList()
    {
        using var provider = new PostgreSqlTestScope();
        var capture = new SqlCapture();
        await using var factory = new PlatformTenantWebApplicationFactory(true, capture);
        factory.Clock.SetUtcNow(new(2027, 8, 1, 9, 0, 0, TimeSpan.Zero));
        using var admin = factory.CreateAuthenticatedClient(superAdmin: true);
        using var applicant = factory.CreateAuthenticatedClient();
        var approved = await TenantActivationApiTests.CreateApprovedTenantAsync(applicant, admin);
        foreach (var (route, table) in new[]
        {
            ("/api/admin/association-registrations?page=2&pageSize=1", "association_registrations"),
            ("/api/admin/tenants?page=2&pageSize=1", "tenants"),
            ($"/api/tenants/{approved.Tenant.TenantId}/subscriptions?page=2&pageSize=1", "tenant_subscriptions"),
            ("/api/admin/support-requests/page?page=2&pageSize=1", "support_requests")
        })
        {
            capture.Commands.Clear();
            using var response = await admin.GetAsync(route);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains(capture.Commands, sql => sql.Contains(table, StringComparison.Ordinal) && sql.Contains("LIMIT", StringComparison.Ordinal) && sql.Contains("OFFSET", StringComparison.Ordinal));
            output.WriteLine("SERVER_SIDE_PAGING " + table);
        }
        capture.Commands.Clear();
        using var plans = await admin.GetAsync("/api/admin/platform/plans");
        Assert.Equal(HttpStatusCode.OK, plans.StatusCode);
        var planSql = Assert.Single(capture.Commands, sql => sql.Contains("FROM platform_plans", StringComparison.Ordinal));
        Assert.DoesNotContain("LIMIT", planSql);
        output.WriteLine("PLAN_LIST_UNPAGED: existing array endpoint has no pagination contract; no server-side pagination claim is made.");
    }

    private sealed class SqlCapture : DbCommandInterceptor
    {
        public ConcurrentBag<string> Commands { get; } = [];
        public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
        {
            Commands.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }
    }
}
