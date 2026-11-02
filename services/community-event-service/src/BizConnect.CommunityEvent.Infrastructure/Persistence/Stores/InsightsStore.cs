using System.Data;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Insights;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
public sealed class InsightsStore(CommunityEventDbContext db) : IInsightsStore
{
    public async Task<T> InSnapshotAsync<T>(Func<DateTimeOffset, Task<T>> read, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var captured = await db.Database.SqlQueryRaw<DateTimeOffset>("SELECT transaction_timestamp() AS \"Value\"").SingleAsync(ct);
        var result = await read(captured);
        await tx.CommitAsync(ct);
        return result;
    }

    public Task<int> CreatedEventsAsync(Guid tenant, DateTimeOffset start, DateTimeOffset end, CancellationToken ct) => db.Events.CountAsync(x => x.TenantId == tenant && x.CreatedAt >= start && x.CreatedAt < end, ct);
    public Task<int> RecordedAttendanceAsync(Guid tenant, DateTimeOffset start, DateTimeOffset end, CancellationToken ct) => (
        from a in db.Attendances
        join e in db.Events on a.EventId equals e.EventId
        where e.TenantId == tenant && a.CheckedInAt >= start && a.CheckedInAt < end
        select a.AttendanceId).CountAsync(ct);
    public Task<int> SurveyResponsesAsync(Guid tenant, DateTimeOffset start, DateTimeOffset end, CancellationToken ct) => (
        from r in db.SurveyResponses
        join s in db.Surveys on r.SurveyId equals s.SurveyId
        where s.TenantId == tenant && r.SubmittedAt >= start && r.SubmittedAt < end
        select r.ResponseId).CountAsync(ct);
    public Task<int> TotalEventsAsync(Guid tenant, CancellationToken ct) => db.Events.CountAsync(x => x.TenantId == tenant, ct);
    public Task<int> ConfirmedRegistrationsAsync(Guid tenant, CancellationToken ct) => (
        from r in db.EventRegistrations
        join e in db.Events on r.EventId equals e.EventId
        where e.TenantId == tenant && r.Status == EventRegistrationStatus.CONFIRMED
        select r.RegistrationId).CountAsync(ct);
    public Task<int> PublishedArticlesAsync(Guid tenant, CancellationToken ct) => db.Articles.CountAsync(x => x.TenantId == tenant && x.Status == ArticleStatus.PUBLISHED, ct);
    public async Task<IReadOnlyList<InsightEvidenceSource>> EventEvidenceAsync(Guid tenant, Guid? after, int take, CancellationToken ct) => await db.Events.AsNoTracking().Where(x => x.TenantId == tenant && (after == null || x.EventId.CompareTo(after.Value) > 0)).OrderBy(x => x.EventId).Select(x => new InsightEvidenceSource(x.EventId, x.EventId, x.CreatedAt, x.CreatedByAccountId)).Take(take).ToArrayAsync(ct);
    public async Task<IReadOnlyList<InsightEvidenceSource>> AttendanceEvidenceAsync(Guid tenant, Guid? after, int take, CancellationToken ct) => await (
        from a in db.Attendances.AsNoTracking()join e in db.Events on a.EventId equals e.EventId
        where e.TenantId == tenant && (after == null || a.AttendanceId.CompareTo(after.Value) > 0)orderby a.AttendanceId
        select new InsightEvidenceSource(a.AttendanceId, a.EventId, a.CheckedInAt, a.CheckedInByAccountId)).Take(take).ToArrayAsync(ct);
}
