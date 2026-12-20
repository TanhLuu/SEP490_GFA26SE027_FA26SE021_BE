using System.Text.Json;
using BizConnect.IAM.Application.Features.Insights;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence;
using BizConnect.IAM.Infrastructure.Persistence.Migrations;
using BizConnect.IAM.IntegrationTests.Common;
using BizConnect.IAM.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Features.Insights;

public sealed class InsightEvidenceTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid tenant = Guid.NewGuid();
    private readonly Guid otherTenant = Guid.NewGuid();

    private OutboxMessage Event(string type, object payload, TimeSpan offset) => new()
    {
        EventId = Guid.NewGuid(), EventType = type, AggregateType = "Account", AggregateId = Guid.NewGuid(),
        PayloadVersion = 1, Payload = JsonSerializer.SerializeToDocument(payload), OccurredAt = Factory.Clock.GetUtcNow() + offset
    };

    private async Task<OutboxMessage[]> SaveAsync(params OutboxMessage[] events)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAMDbContext>();
        db.OutboxMessages.AddRange(events);
        await db.SaveChangesAsync();
        return events;
    }

    private async Task<List<InsightEvidence>> ReadAllAsync(Guid? scope, int size)
    {
        var items = new List<InsightEvidence>();
        Guid? after = null;
        for (var page = 0; page < 50; page++)
        {
            using var request = Factory.Services.CreateScope();
            var result = await request.ServiceProvider.GetRequiredService<IInsightsReader>().EvidenceAsync(scope, "outbox", after, size, default);
            items.AddRange(result.Items);
            if (result.Next is null) return items;
            after = result.Next;
        }
        throw new InvalidOperationException("Evidence paging did not finish.");
    }

    [Fact]
    public async Task EachScopeReadsOnlyItsOwnEvents_PageByPageInTimeOrder()
    {
        var mine = await SaveAsync(
            Event("RoleAssignmentGranted", new { TargetScopeType = ScopeType.TENANT, TargetScopeId = tenant }, TimeSpan.FromMinutes(3)),
            Event("CustomRoleCreated", new { ownerScopeType = "TENANT", ownerScopeId = tenant }, TimeSpan.FromMinutes(1)),
            Event("RoleAssignmentRevoked", new { TargetScopeType = ScopeType.PLATFORM, OwnerScopeType = OwnerScopeType.TENANT, OwnerScopeId = tenant }, TimeSpan.FromMinutes(2)),
            Event("RoleAssignmentGranted", new { TargetScopeType = ScopeType.TENANT, TargetScopeId = tenant }, TimeSpan.FromMinutes(2)),
            Event("RoleAssignmentGranted", new { TargetScopeType = ScopeType.TENANT, TargetScopeId = tenant }, TimeSpan.FromMinutes(2)));
        var others = await SaveAsync(
            Event("RoleAssignmentGranted", new { TargetScopeType = ScopeType.TENANT, TargetScopeId = otherTenant }, TimeSpan.FromMinutes(2)));
        var platform = await SaveAsync(
            Event("AccountLoggedIn", new { accountId = Guid.NewGuid() }, TimeSpan.FromMinutes(1)),
            Event("RoleAssignmentGranted", new { TargetScopeType = ScopeType.COMPANY, TargetScopeId = Guid.NewGuid() }, TimeSpan.FromMinutes(2)));

        var read = await ReadAllAsync(tenant, size: 2);

        Assert.Equal(mine.Select(x => x.EventId).Order(), read.Select(x => x.EventId).Order());
        Assert.All(read, x => Assert.Equal(tenant, x.TenantId));
        Assert.Equal(read.Select(x => x.OccurredAt).Order(), read.Select(x => x.OccurredAt));
        Assert.Equal(others.Select(x => x.EventId), (await ReadAllAsync(otherTenant, size: 100)).Select(x => x.EventId));
        Assert.Equal(platform.Select(x => x.EventId).Order(), (await ReadAllAsync(null, size: 1)).Select(x => x.EventId).Order());
    }

    [Fact]
    public async Task ACursorThatIsNotAnAccountEvent_IsRejected()
    {
        using var scope = Factory.Services.CreateScope();
        var reader = scope.ServiceProvider.GetRequiredService<IInsightsReader>();

        await Assert.ThrowsAsync<ArgumentException>(() => reader.EvidenceAsync(tenant, "outbox", Guid.NewGuid(), 10, default));
    }

    [Fact]
    public async Task EventsWrittenBeforeTheColumn_AreFiledByTheSameRule()
    {
        var events = await SaveAsync(
            Event("RoleAssignmentGranted", new { TargetScopeType = ScopeType.TENANT, TargetScopeId = tenant }, TimeSpan.Zero),
            Event("CustomRoleCreated", new { ownerscopetype = "TENANT", OWNERSCOPEID = tenant }, TimeSpan.Zero),
            Event("RoleAssignmentRevoked", new { TargetScopeType = ScopeType.PLATFORM, OwnerScopeType = OwnerScopeType.TENANT, OwnerScopeId = tenant }, TimeSpan.Zero),
            Event("RoleAssignmentGranted", new { TargetScopeType = ScopeType.TENANT, TargetScopeId = "not-a-guid", OwnerScopeType = 1, OwnerScopeId = tenant }, TimeSpan.Zero),
            Event("RoleAssignmentGranted", new { TargetScopeType = ScopeType.TENANT, TargetScopeId = Guid.Empty }, TimeSpan.Zero),
            Event("RoleAssignmentGranted", new { TargetScopeType = ScopeType.COMPANY, TargetScopeId = tenant }, TimeSpan.Zero),
            Event("AccountLoggedIn", new { accountId = Guid.NewGuid() }, TimeSpan.Zero));
        var expected = events.ToDictionary(x => x.EventId, x => x.TenantId);
        Assert.Equal([tenant, tenant, tenant, null, null, null, null], events.Select(x => x.TenantId));

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAMDbContext>();
        await db.OutboxMessages.ExecuteUpdateAsync(x => x.SetProperty(e => e.TenantId, (Guid?)null));
        var backfill = new FileAccountEventsByAssociation().UpOperations.OfType<SqlOperation>().Single();
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync();
        await using (var command = connection.CreateCommand()) { command.CommandText = backfill.Sql; await command.ExecuteNonQueryAsync(); }

        var filed = await db.OutboxMessages.AsNoTracking().ToDictionaryAsync(x => x.EventId, x => x.TenantId);
        Assert.Equal(expected, filed);
    }
}
