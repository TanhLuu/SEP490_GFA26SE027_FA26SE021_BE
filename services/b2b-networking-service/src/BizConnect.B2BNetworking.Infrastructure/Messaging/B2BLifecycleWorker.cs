using BizConnect.B2BNetworking.Application.Common;
using System.Text.Json;
using BizConnect.B2BNetworking.Application.Features.MembershipBenefits;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.B2BNetworking.Infrastructure.Messaging;

public sealed class B2BLifecycleMaintenance(B2BNetworkingDbContext db, Application.Common.IClock clock)
{
    public async Task RunAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            var departures = await (from m in db.Memberships
                                    join p in db.BusinessNeeds on m.CompanyId equals p.CompanyId
                                    where m.Status == "CANCELLED" && p.Status != BusinessNeedStatus.CLOSED &&
                                        p.Scopes.Any(s => s.TenantId == m.TenantId && s.AddedAt <= m.UpdatedAt)
                                    select new { m.CompanyId, m.TenantId, m.UpdatedAt }).Distinct().Take(20).ToListAsync(ct);
            foreach (var pair in departures)
                await DepartedMembershipPosts.RemoveAsync(db, pair.CompanyId, pair.TenantId, now, ct, pair.UpdatedAt);

            var posts = await db.BusinessNeeds.Include(x => x.Scopes)
                .Where(x => (x.Status == BusinessNeedStatus.ACTIVE || x.Status == BusinessNeedStatus.PAUSED) && x.ExpiresAt <= now)
                .OrderBy(x => x.ExpiresAt).ThenBy(x => x.BusinessNeedId).Take(50).ToListAsync(ct);
            foreach (var post in posts)
            {
                var releaseQuota = post.Status == BusinessNeedStatus.ACTIVE;
                post.CloseAutomatically(now);
                if (releaseQuota) foreach (var scope in post.Scopes)
                {
                    var release = MemberBenefitGate.Reservation(scope.TenantId, post.CompanyId, "B2B_ACTIVE_BUSINESS_NEED",
                        $"need-auto-close:{post.BusinessNeedId:N}:{post.Version}:{scope.TenantId:N}", post.BusinessNeedId.ToString("N"));
                    db.Outbox.Add(new OutboxMessage { EventId = Guid.NewGuid(), EventType = MemberBenefitReleaseQueue.EventType,
                        AggregateType = "MembershipBenefit", AggregateId = post.CompanyId, PayloadVersion = 1,
                        Payload = JsonSerializer.Serialize(release), OccurredAt = now });
                }
            }
            var meetings = await db.Meetings.Where(x => x.Status == MeetingStatus.PROPOSED && x.StartsAt <= now)
                .OrderBy(x => x.MeetingId).Take(50).ToListAsync(ct);
            foreach (var meeting in meetings)
            {
                meeting.ExpireProposal(now);
                db.MeetingHistories.Add(MeetingHistoryRules.Record(meeting.MeetingId, "EXPIRED", "Quá giờ bắt đầu nhưng lịch hẹn chưa được xác nhận", null, now));
                db.Outbox.Add(new OutboxMessage
                {
                    EventId = Guid.NewGuid(), EventType = "BizConnect.B2BNetworking.MeetingCancelled.v1", AggregateType = "Meeting",
                    AggregateId = meeting.MeetingId, PayloadVersion = 1, OccurredAt = now,
                    Payload = JsonSerializer.Serialize(new Application.Features.Meetings.MeetingChangedV1(meeting.MeetingId, meeting.ConnectionId,
                        meeting.Status.ToString(), meeting.Version, meeting.StartsAt, meeting.EndsAt))
                });
            }
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        }
        // Quota release is committed in the same outbox transaction and delivered by its existing retry worker.
    }
}

public sealed class B2BLifecycleWorker(IServiceScopeFactory scopes, ILogger<B2BLifecycleWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<B2BLifecycleMaintenance>().RunAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch { logger.LogWarning("B2B lifecycle maintenance will retry."); }
            try { await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
