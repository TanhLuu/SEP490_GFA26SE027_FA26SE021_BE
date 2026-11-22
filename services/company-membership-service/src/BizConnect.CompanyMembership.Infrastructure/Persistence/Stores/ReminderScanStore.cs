using BizConnect.CompanyMembership.Application.Features.MembershipNotices;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;
public sealed class ReminderScanStore(CompanyMembershipDbContext db) : IReminderScanStore
{
    public Task<Dictionary<Guid, int[]>> PoliciesAsync(CancellationToken ct) => db.MembershipReminderPolicies.AsNoTracking().ToDictionaryAsync(x => x.TenantId, x => x.DaysBefore, ct);
    public Task<Membership[]> MembersAsync(DateTimeOffset now, DateTimeOffset horizon, CancellationToken ct) => db.Memberships.AsNoTracking().Where(x => x.Status == MembershipStatus.ACTIVE && x.EndsAt != null && x.EndsAt > now && x.EndsAt <= horizon).OrderBy(x => x.EndsAt).Take(500).ToArrayAsync(ct);
    public Task<CompanyVerificationCase[]> VerificationsAsync(DateTimeOffset now, DateTimeOffset horizon, CancellationToken ct) => db.CompanyVerificationCases.AsNoTracking().Where(x => x.Kind == VerificationCaseKind.REVERIFICATION && x.Status == VerificationCaseStatus.AWAITING_OWNER && x.DueAt != null && x.DueAt > now && x.DueAt <= horizon).OrderBy(x => x.DueAt).Take(500).ToArrayAsync(ct);
    public Task<int> InsertAsync(OutboxMessage fact, DateTimeOffset now, CancellationToken ct) => db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO public."OutboxMessage" (event_id, event_type, aggregate_type, aggregate_id, payload_version, payload, occurred_at, status, retry_count)
                    VALUES ({fact.EventId}, {fact.EventType}, {fact.AggregateType}, {fact.AggregateId}, 1, CAST({fact.Payload} AS jsonb), {now}, 'PENDING', 0)
                    ON CONFLICT (event_id) DO NOTHING
                    """, ct);
}
