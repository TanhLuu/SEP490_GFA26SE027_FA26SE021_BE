using BizConnect.PlatformTenant.Application.Features.SupportNotifications;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;

namespace BizConnect.PlatformTenant.UnitTests.Common;

public sealed class FakeSupportNotices : ISupportNoticeOutbox, ISupportNoticeReader, ISupportNoticeRecipients, IInAppNoticeSender
{
    public List<OutboxMessage> Rows { get; } = [];
    public Tenant Tenant { get; } = TestData.Tenant();
    public Guid[] Accounts { get; set; } = [TestData.AccountId];
    public List<(Guid Resource, string Side)> RecipientCalls { get; } = [];
    public List<InAppNotice> Sent { get; } = [];
    public List<(Guid Event, string? Error)> Completions { get; } = [];
    public int Claims { get; private set; }
    public bool Configured { get; set; } = true;
    public Exception? Failure { get; set; }
    public SupportMessageKind MessageKind { get; set; } = SupportMessageKind.REPLY;
    public FakeSupportNotices() => TestData.Term(Tenant);
    public OutboxMessage Add(string type, string payload)
    {
        var row = OutboxMessageRules.Create(Guid.NewGuid(), type, "Tenant", Tenant.TenantId, 1, payload, TestData.Now);
        Rows.Add(row);
        return row;
    }
    public bool IsConfigured() => Configured;
    public Task<ClaimedNotice?> ClaimNextAsync(IReadOnlyList<string> types, DateTimeOffset now, TimeSpan lease, CancellationToken ct)
    {
        Claims++;
        var row = Rows.Where(r => types.Contains(r.EventType) && (r.Status == OutboxMessageStatus.PENDING || r.Status == OutboxMessageStatus.FAILED && r.NextAttemptAt <= now) && (r.LeaseUntil is null || r.LeaseUntil <= now)).OrderBy(r => r.OccurredAt).ThenBy(r => r.EventId).FirstOrDefault();
        if (row is null) return Task.FromResult<ClaimedNotice?>(null);
        row.Claim(Guid.NewGuid(), now, lease);
        return Task.FromResult<ClaimedNotice?>(new(row.EventId, row.ClaimToken!.Value, row.EventType, row.Payload, row.RetryCount));
    }
    public Task CompleteAsync(ClaimedNotice notice, string? error, DateTimeOffset now, CancellationToken ct)
    {
        var row = Rows.SingleOrDefault(r => r.EventId == notice.EventId && r.ClaimToken == notice.ClaimToken && r.LeaseUntil > now);
        if (row is null) return Task.CompletedTask;
        Completions.Add((notice.EventId, error));
        row.Status = error is null ? OutboxMessageStatus.PUBLISHED : OutboxMessageStatus.FAILED;
        row.LastError = error;
        if (error is null) { row.PublishedAt = now; row.NextAttemptAt = null; }
        else { row.RetryCount++; row.NextAttemptAt = now.AddMinutes(Math.Min(60, 1 + notice.RetryCount * 2)); }
        row.ClaimToken = null;
        row.LeaseUntil = null;
        return Task.CompletedTask;
    }
    public Task<TenantSubscription> SubscriptionAsync(Guid tenant, Guid term, CancellationToken ct) => Task.FromResult(Tenant.Subscriptions.Single(s => s.TenantId == tenant && s.SubscriptionId == term));
    public Task<TenantSubscription[]> SubscriptionsAsync(Guid tenant, CancellationToken ct) => Task.FromResult(Tenant.Subscriptions.Where(s => s.TenantId == tenant).ToArray());
    public Task<bool> IsTenantActiveAsync(Guid tenant, CancellationToken ct) => Task.FromResult(Tenant.TenantId == tenant && Tenant.Status == TenantStatus.ACTIVE);
    public Task<Tenant> TenantAsync(Guid tenant, CancellationToken ct) => Task.FromResult(Tenant.TenantId == tenant ? Tenant : throw new InvalidOperationException("Tenant missing"));
    public Task<Guid[]> AssignedAdministratorsAsync(Guid tenant, CancellationToken ct) => Task.FromResult(Accounts);
    public Task<SupportMessageKind> MessageKindAsync(Guid request, Guid message, CancellationToken ct) => Task.FromResult(MessageKind);
    public Task<Guid[]> ForTenantAsync(Guid tenant, string side, CancellationToken ct) { RecipientCalls.Add((tenant, side)); return Task.FromResult(Accounts); }
    public Task<Guid[]> ForCompanyAsync(Guid company, string side, CancellationToken ct) { RecipientCalls.Add((company, side)); return Task.FromResult(Accounts); }
    public Task SendAsync(InAppNotice notice, CancellationToken ct) { if (Failure is not null) throw Failure; Sent.Add(notice); return Task.CompletedTask; }
}
