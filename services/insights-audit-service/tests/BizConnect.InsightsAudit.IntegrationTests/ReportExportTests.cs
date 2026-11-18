using System.Security.Cryptography;
using BizConnect.InsightsAudit.Application.Features.Exports;
using BizConnect.InsightsAudit.Application.Features.Exports.Commands.ProcessExports;
using BizConnect.InsightsAudit.Application.Features.Reports;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;
using BizConnect.InsightsAudit.Infrastructure.External;
using BizConnect.InsightsAudit.Infrastructure.Persistence.Stores;
using BizConnect.InsightsAudit.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace BizConnect.InsightsAudit.IntegrationTests;

// Feature 13 "Reports and audit" of the Test Report.
public sealed class ReportExportTests(InsightsDatabase fixture) : IClassFixture<InsightsDatabase>
{
    private static readonly DateTimeOffset Now = new(2026, 11, 16, 0, 0, 0, TimeSpan.Zero);
    private sealed class Clock : TimeProvider { public override DateTimeOffset GetUtcNow() => Now; }

    [Fact(DisplayName = "IT-INSIGHTS-001: A queued report export is processed into a downloadable file with checksum, kept for 7 days")]
    public async Task IT_INSIGHTS_001_ExportBecomesDownloadableFile()
    {
        await using var db = fixture.Open();
        var files = new Files();
        var store = new ExportStore(db, files, new Clock());
        var actor = Guid.NewGuid(); var tenant = Guid.NewGuid();
        var job = await store.QueueAsync(tenant, actor, new("MEMBERSHIP", "XLSX", new(Now.AddDays(-30), Now)), null, default);
        await new ProcessExportsCommandHandler(new ExportJobStore(db), files, new ExportRendering(),
            new Reports(), null!, new Clock(), new(), new Diagnostics()).Handle(new(), default);
        var saved = await db.ReportExports.AsNoTracking().SingleAsync(x => x.ReportExportJobId == job.Id);
        Assert.Equal(ExportJobStatus.READY, saved.Status);
        Assert.Equal(Now.AddDays(7), saved.ExpiresAt);
        var download = await store.DownloadAsync(job.Id, false, tenant, actor, default);
        Assert.Equal(files.Content[saved.ObjectKey!], download.Bytes);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(download.Bytes)).ToLowerInvariant(), saved.ChecksumSha256);
    }

    [Fact(DisplayName = "IT-INSIGHTS-002: Two concurrent export requests against a queue of one accept exactly one")]
    public async Task IT_INSIGHTS_002_ExportQueueCapacityHolds()
    {
        await using var first = fixture.Open(); await using var second = fixture.Open();
        var actor = Guid.NewGuid(); var tenant = Guid.NewGuid();
        async Task<bool> Queue(ExportStore store)
        {
            try { await store.QueueAsync(tenant, actor, new("MEMBERSHIP", "XLSX", new(Now.AddDays(-1), Now)), null, default, capacity: 1); return true; }
            catch (InsightsFailure error) when (error.Code == "EXPORT_QUEUE_FULL" && error.Kind == InsightsFailureKind.RateLimited) { return false; }
        }
        var result = await Task.WhenAll(Queue(new(first, new Files(), new Clock())), Queue(new(second, new Files(), new Clock())));
        Assert.Single(result, x => x);
    }

    [Fact(DisplayName = "IT-INSIGHTS-003: An audit event delivered twice is stored once")]
    public async Task IT_INSIGHTS_003_DuplicateEventStoredOnce()
    {
        var id = Guid.NewGuid(); InboxMessage Message() => new() { EventId = id, EventType = "audit.recorded.v1", ProducerService = "iam-service", PayloadVersion = 1, Payload = "{}", OccurredAt = DateTimeOffset.UtcNow, ReceivedAt = DateTimeOffset.UtcNow, Status = InboxStatus.PROCESSED };
        await using (var db = fixture.Open()) { db.Add(Message()); await db.SaveChangesAsync(); }
        await using var duplicate = fixture.Open(); duplicate.Add(Message()); await InsightsDatabase.Reject(() => duplicate.SaveChangesAsync(), PostgresErrorCodes.UniqueViolation);
    }

    private sealed class Files : IExportFiles
    {
        public Dictionary<string, byte[]> Content = [];
        public Task WriteAsync(string key, byte[] bytes, CancellationToken ct) { Content[key] = bytes; return Task.CompletedTask; }
        public Task<byte[]> ReadAsync(string key, CancellationToken ct) => Task.FromResult(Content[key]);
        public void Delete(string key) => Content.Remove(key);
    }
    private sealed class Reports : IReportStore
    {
        public Task<ReportResult> ReportAsync(Guid tenant, string code, PeriodFilter period, CancellationToken ct) =>
            Task.FromResult(new ReportResult(code, tenant, period, [new("MEMBERSHIP_ACTIVE", "COUNT", "CURRENT_STATE_AT_CAPTURE", MetricDimensionType.NONE,
                null, null, 1, period.Start, period.End, Now)], [], "OBSERVED_DATA"));
        public Task CaptureAsync(OwnerMetric metric, CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class Diagnostics : IExportDiagnostics { public void Failed(Guid job, string code) { } }
}
