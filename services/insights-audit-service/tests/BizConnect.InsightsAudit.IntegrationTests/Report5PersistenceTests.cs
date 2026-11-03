using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;
namespace BizConnect.InsightsAudit.IntegrationTests;

public sealed partial class Report5PersistenceTests(Report5Fixture fixture) : IClassFixture<Report5Fixture>
{
    [Fact(DisplayName = "IT-INSIGHTS-001: Duplicate inbox events cannot create two processing reservations")]
    public async Task Inbox_event_identity_is_unique()
    {
        var id = Guid.NewGuid(); InboxMessage Message() => new() { EventId = id, EventType = "audit.recorded.v1", ProducerService = "iam-service", PayloadVersion = 1, Payload = "{}", OccurredAt = DateTimeOffset.UtcNow, ReceivedAt = DateTimeOffset.UtcNow, Status = InboxStatus.PENDING };
        await using (var db = fixture.Open()) { db.Add(Message()); await db.SaveChangesAsync(); }
        await using var duplicate = fixture.Open(); duplicate.Add(Message()); await Report5Fixture.Reject(() => duplicate.SaveChangesAsync(), PostgresErrorCodes.UniqueViolation);
    }
    [Fact(DisplayName = "IT-INSIGHTS-002: Persisted metric catalog code is unique")]
    public async Task Metric_definition_identity_is_unique()
    {
        var code = "R5_" + Guid.NewGuid().ToString("N"); await using (var db = fixture.Open()) { db.Add(new MetricDefinition { MetricDefinitionId = Guid.NewGuid(), Code = code, Unit = "COUNT" }); await db.SaveChangesAsync(); }
        await using var duplicate = fixture.Open(); duplicate.Add(new MetricDefinition { MetricDefinitionId = Guid.NewGuid(), Code = code, Unit = "COUNT" }); await Report5Fixture.Reject(() => duplicate.SaveChangesAsync(), PostgresErrorCodes.UniqueViolation);
    }
    [Fact(DisplayName = "IT-INSIGHTS-003: Report and audit HTTP endpoints require authentication")]
    public async Task Api_protects_reports()
    { await using var api = fixture.Api(); await api.AssertAnonymousDenied($"/api/insights/tenants/{Guid.NewGuid()}/reports/membership", "/api/admin/insights/audit"); }
}
