using BizConnect.InsightsAudit.Application.Features.Exports;
using BizConnect.InsightsAudit.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using static BizConnect.InsightsAudit.Infrastructure.Persistence.Stores.StoreSupport;

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Stores;

public sealed class ExportJobStore(InsightsAuditDbContext db) : IExportJobStore
{
    public async Task<IExportJobSession> OpenAsync(CancellationToken ct)
    {
        await db.Database.OpenConnectionAsync(ct);
        return new Session(db);
    }
    private sealed class Session(InsightsAuditDbContext db) : IExportJobSession
    {
        public async Task<IReadOnlyList<ExportWorkItem>> ExpiredAsync(DateTimeOffset now, CancellationToken ct)
        {
            var reports = await db.ReportExports.Where(x => x.Status == ExportJobStatus.READY && x.ExpiresAt <= now)
                .OrderBy(x => x.ExpiresAt).Take(20).ToArrayAsync(ct);
            var audits = await db.AuditExports.Where(x => x.Status == ExportJobStatus.READY && x.ExpiresAt <= now)
                .OrderBy(x => x.ExpiresAt).Take(20).ToArrayAsync(ct);
            return reports.Select(x => new ExportWorkItem(x, null)).Concat(audits.Select(x => new ExportWorkItem(null, x))).ToArray();
        }
        public async Task<IReadOnlyList<ExportJobKey>> PendingAsync(CancellationToken ct)
        {
            var reports = await db.ReportExports.AsNoTracking().Where(x => x.Status == ExportJobStatus.QUEUED || x.Status == ExportJobStatus.PROCESSING)
                .OrderBy(x => x.RequestedAt).Take(10).Select(x => new ExportJobKey(x.ReportExportJobId, false)).ToArrayAsync(ct);
            var audits = await db.AuditExports.AsNoTracking().Where(x => x.Status == ExportJobStatus.QUEUED || x.Status == ExportJobStatus.PROCESSING)
                .OrderBy(x => x.RequestedAt).Take(10).Select(x => new ExportJobKey(x.AuditExportJobId, true)).ToArrayAsync(ct);
            return reports.Concat(audits).ToArray();
        }
        public async Task<IAsyncDisposable?> TryLockAsync(Guid id, CancellationToken ct)
        {
            var key = LockId("export-job:" + id);
            var acquired = await db.Database.SqlQueryRaw<bool>("SELECT pg_try_advisory_lock({0}) AS \"Value\"", key).SingleAsync(ct);
            return acquired ? new Lease(db, key) : null;
        }
        public async Task<ExportWorkItem> LoadAsync(ExportJobKey key, CancellationToken ct)
        {
            db.ChangeTracker.Clear();
            return key.Audit
                ? new(null, await db.AuditExports.SingleAsync(x => x.AuditExportJobId == key.Id, ct))
                : new(await db.ReportExports.SingleAsync(x => x.ReportExportJobId == key.Id, ct), null);
        }
        public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
        public async ValueTask DisposeAsync() => await db.Database.CloseConnectionAsync();
    }
    private sealed class Lease(InsightsAuditDbContext db, long key) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync() =>
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_unlock({0})", [key], CancellationToken.None);
    }
}
