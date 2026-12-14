using BizConnect.B2BNetworking.Infrastructure.Messaging;
using System.Text.Json;
using BizConnect.B2BNetworking.Application.Features.MembershipBenefits;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;

// Runs in the projection transaction, and in maintenance for cancellations recorded before deployment.
internal static class DepartedMembershipPosts
{
    public static async Task RemoveAsync(B2BNetworkingDbContext db, Guid company, Guid tenant,
        DateTimeOffset now, CancellationToken ct, DateTimeOffset? cutoff = null)
    {
        var posts = await db.BusinessNeeds.Include(p => p.Scopes)
            .Where(p => p.CompanyId == company && p.Status != BusinessNeedStatus.CLOSED &&
                p.Scopes.Any(s => s.TenantId == tenant && (cutoff == null || s.AddedAt <= cutoff))).ToListAsync(ct);
        foreach (var post in posts)
        {
            if (!post.Scopes.Any(s => s.TenantId == tenant)) continue;
            var active = post.Status == BusinessNeedStatus.ACTIVE;
            db.BusinessNeedScopes.Remove(post.Scopes.Single(s => s.TenantId == tenant));
            post.RemoveMembershipScope(tenant, now);
            if (!active) continue;
            var request = MemberBenefitGate.Reservation(tenant, company, "B2B_ACTIVE_BUSINESS_NEED",
                $"need-departure:{post.BusinessNeedId:N}:{post.Version}:{tenant:N}", post.BusinessNeedId.ToString("N"));
            db.Outbox.Add(new OutboxMessage
            {
                EventId = Guid.NewGuid(), EventType = MemberBenefitReleaseQueue.EventType,
                AggregateType = "MembershipBenefit", AggregateId = company, PayloadVersion = 1,
                Payload = JsonSerializer.Serialize(request), OccurredAt = now
            });
        }
    }
}
