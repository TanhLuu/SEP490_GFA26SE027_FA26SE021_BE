using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Application.Features.SupportNotifications.Commands.DispatchSupportNotice;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportNotifications.Commands;

// FN-018-01 Send request to the correct handling party
public sealed class DispatchSupportNoticeTests
{
    private readonly FakeSupportNotices _store = new();
    private readonly TestClock _clock = new();

    private Task<bool> Dispatch(CancellationToken ct = default) =>
        new DispatchSupportNoticeCommandHandler(_store, _store, _store, _store, _clock).Handle(new(), ct);
    private OutboxMessage Support() => _store.Add(SupportRules.NoticeEvent, JsonSerializer.Serialize(new { TenantId = TestData.TenantId, RequestId = Guid.NewGuid(), MessageId = Guid.NewGuid(), Side = "SA" }));

    [Fact, UnitCase("FN-018-01", "UTCID04", "N", Pre = "Due support update and configured notification target", Input = "Dispatch tick; then replay the same request",
        Return = "One notice sent and lease acknowledged; replay does not repeat the state change or side effects", Exception = "None")]
    public async Task FN018_01_UTCID04_PublishesSupportUpdateAndAcknowledgesOnlyOnce()
    {
        var row = Support();

        Assert.True(await Dispatch());
        Assert.Equal(("SUPPORT_UPDATED", "SUPPORT_REQUEST"), (Assert.Single(_store.Sent).TopicCode, _store.Sent[0].ObjectType));
        Assert.Equal(OutboxMessageStatus.PUBLISHED, row.Status);
        Assert.Null(row.ClaimToken);
        Assert.Null(Assert.Single(_store.Completions).Error);
        Assert.False(await Dispatch());
        Assert.Single(_store.Sent);
        Assert.Single(_store.Completions);
    }

    [Fact, UnitCase("FN-018-01", "UTCID10", "A", Pre = "Notification target not configured", Input = "Dispatch tick",
        Return = "Notice remains available for later delivery", Exception = "None")]
    public async Task FN018_01_UTCID10_UnconfiguredSenderDoesNotClaimWork()
    {
        Support();
        _store.Configured = false;

        Assert.False(await Dispatch());
        Assert.Equal(0, _store.Claims);
        Assert.Empty(_store.Completions);
    }

    [Fact, UnitCase("FN-018-01", "UTCID11", "A", Pre = "Notification service unavailable", Input = "Due notice",
        Return = "Failure recorded with bounded retry time", Exception = "None")]
    public async Task FN018_01_UTCID11_FailedDeliverySchedulesRetry()
    {
        var row = Support();
        _store.Failure = new HttpRequestException("notification offline");

        Assert.True(await Dispatch());
        Assert.Equal((OutboxMessageStatus.FAILED, 1), (row.Status, row.RetryCount));
        Assert.Equal("SUPPORT_NOTIFICATION_UNAVAILABLE", row.LastError);
        Assert.Equal(_clock.Now.AddMinutes(1), row.NextAttemptAt);
        Assert.Empty(_store.Sent);
    }

    [Fact, UnitCase("FN-018-01", "UTCID12", "A", Pre = "IAM returns no recipients", Input = "Due support notice",
        Return = "No broadcast; retry recorded", Exception = "None")]
    public async Task FN018_01_UTCID12_EmptyRecipientSetIsNotBroadcast()
    {
        var row = Support();
        _store.Accounts = [];

        await Dispatch();

        Assert.Equal(OutboxMessageStatus.FAILED, row.Status);
        Assert.Empty(_store.Sent);
    }

    [Fact, UnitCase("FN-018-01", "UTCID05", "N", Pre = "Company support reply targets the business requester", Input = "Support reply event",
        Return = "Only original account receives notice", Exception = "None")]
    public async Task FN018_01_UTCID05_CompanyReplyNotifiesOnlyOriginalRequester()
    {
        var requester = Guid.NewGuid();
        _store.Add(SupportRules.NoticeEvent, JsonSerializer.Serialize(new { TenantId = (Guid? )null, RequestId = Guid.NewGuid(), MessageId = Guid.NewGuid(), Side = "BUSINESS", CompanyId = TestData.CompanyId, RequesterAccountId = requester }));

        await Dispatch();

        Assert.Equal(requester, Assert.Single(Assert.Single(_store.Sent).RecipientAccountIds));
        Assert.Empty(_store.RecipientCalls);
    }

    [Fact, UnitCase("FN-018-01", "UTCID06", "N", Pre = "Association is not operating and has no tenant grants yet", Input = "Legal approval notice for AA",
        Return = "Assigned administrator notified without tenant grant lookup", Exception = "None")]
    public async Task FN018_01_UTCID06_NewLegalDossierUsesAssignedAdministrator()
    {
        _store.Tenant.Status = TenantStatus.PENDING;
        _store.Add(AssociationVerificationRules.NoticeEvent, JsonSerializer.Serialize(new { TenantId = TestData.TenantId, VerificationId = Guid.NewGuid(), Status = "APPROVED", Kind = "INITIAL", Side = "AA" }));

        await Dispatch();
        var sent = Assert.Single(_store.Sent);

        Assert.Null(sent.TenantId);
        Assert.Equal(_store.Accounts, sent.RecipientAccountIds);
        Assert.Empty(_store.RecipientCalls);
    }

    [Fact, UnitCase("FN-018-01", "UTCID07", "N", Pre = "Association suspended for 'Legal review'; status event queued", Input = "Tenant suspension event",
        Return = "Tenant-scoped status notification", Exception = "None")]
    public async Task FN018_01_UTCID07_PublishesTenantStatusChange()
    {
        _store.Add("platform.tenant.status_changed.v1", JsonSerializer.Serialize(new { TenantId = TestData.TenantId, Status = "SUSPENDED", Reason = "Legal review" }));

        await Dispatch();
        var sent = Assert.Single(_store.Sent);

        Assert.Equal(("TENANT_STATUS_CHANGED", "TENANT", TestData.TenantId), (sent.TopicCode, sent.ObjectType, sent.ObjectId));
        Assert.Contains("Legal review", sent.Body);
    }

    [Fact, UnitCase("FN-018-01", "UTCID08", "N", Pre = "Current active term ends in 24 hours; no paid successor", Input = "One-day reminder",
        Return = "Renewal notification sent", Exception = "None")]
    public async Task FN018_01_UTCID08_SendsCurrentRenewalReminder()
    {
        var term = _store.Tenant.Subscriptions[0];
        term.EndsAt = _clock.Now.AddDays(1);
        _store.Add(SubscriptionRenewalNotice.EventType, JsonSerializer.Serialize(new { term.TenantId, term.SubscriptionId, term.EndsAt, Days = 1 }));

        await Dispatch();

        Assert.Equal(SubscriptionRenewalNotice.Topic, Assert.Single(_store.Sent).TopicCode);
    }
}
