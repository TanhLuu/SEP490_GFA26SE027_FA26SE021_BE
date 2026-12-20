using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.SupportNotifications;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Application.Features.SupportNotifications.Commands.DispatchSupportNotice;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportNotifications.Commands.DispatchSupportNotice;

/// <summary>
/// Send notices only to the intended recipients. Acknowledge once, retry failed deliveries and never
/// broadcast an empty recipient list.
/// </summary>
[Trait("Scope", "Core")]
public sealed class DispatchSupportNoticeCommandHandlerTests
{
    private readonly FakeSupportNotices _store = new();
    private readonly TestClock _clock = new();

    private Task<bool> Dispatch(CancellationToken ct = default) =>
        new DispatchSupportNoticeCommandHandler(_store, _store, _store, _store, _clock).Handle(new(), ct);
    private OutboxMessage Support() => _store.Add(SupportRules.NoticeEvent, JsonSerializer.Serialize(new { TenantId = TestData.TenantId, RequestId = Guid.NewGuid(), MessageId = Guid.NewGuid(), Side = "SA" }));

    [Fact]
    public async Task PublishesSupportUpdateAndAcknowledgesOnlyOnce()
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

    [Fact]
    public async Task UnconfiguredSenderDoesNotClaimWork()
    {
        Support();
        _store.Configured = false;

        Assert.False(await Dispatch());
        Assert.Equal(0, _store.Claims);
        Assert.Empty(_store.Completions);
    }

    [Fact]
    public async Task FailedDeliverySchedulesRetry()
    {
        var row = Support();
        _store.Failure = new HttpRequestException("notification offline");

        Assert.True(await Dispatch());
        Assert.Equal((OutboxMessageStatus.FAILED, 1), (row.Status, row.RetryCount));
        Assert.Equal("SUPPORT_NOTIFICATION_UNAVAILABLE", row.LastError);
        Assert.Equal(_clock.Now.AddMinutes(1), row.NextAttemptAt);
        Assert.Empty(_store.Sent);
    }

    [Fact]
    public async Task EmptyRecipientSetIsNotBroadcast()
    {
        var row = Support();
        _store.Accounts = [];

        await Dispatch();

        Assert.Equal(OutboxMessageStatus.FAILED, row.Status);
        Assert.Empty(_store.Sent);
    }

    [Fact]
    public async Task CompanyReplyNotifiesOnlyOriginalRequester()
    {
        var requester = Guid.NewGuid();
        _store.Add(SupportRules.NoticeEvent, JsonSerializer.Serialize(new { TenantId = (Guid? )null, RequestId = Guid.NewGuid(), MessageId = Guid.NewGuid(), Side = "BUSINESS", CompanyId = TestData.CompanyId, RequesterAccountId = requester }));

        await Dispatch();

        Assert.Equal(requester, Assert.Single(Assert.Single(_store.Sent).RecipientAccountIds));
        Assert.Empty(_store.RecipientCalls);
    }

    [Fact]
    public async Task NewLegalDossierUsesAssignedAdministrator()
    {
        _store.Tenant.Status = TenantStatus.PENDING;
        _store.Add(AssociationVerificationRules.NoticeEvent, JsonSerializer.Serialize(new { TenantId = TestData.TenantId, VerificationId = Guid.NewGuid(), Status = "APPROVED", Kind = "INITIAL", Side = "AA" }));

        await Dispatch();
        var sent = Assert.Single(_store.Sent);

        Assert.Null(sent.TenantId);
        Assert.Equal(_store.Accounts, sent.RecipientAccountIds);
        Assert.Empty(_store.RecipientCalls);
    }

    [Fact]
    public async Task PublishesTenantStatusChange()
    {
        _store.Add("platform.tenant.status_changed.v1", JsonSerializer.Serialize(new { TenantId = TestData.TenantId, Status = "SUSPENDED", Reason = "Legal review" }));

        await Dispatch();
        var sent = Assert.Single(_store.Sent);

        Assert.Equal(("TENANT_STATUS_CHANGED", "TENANT", TestData.TenantId), (sent.TopicCode, sent.ObjectType, sent.ObjectId));
        Assert.Contains("Legal review", sent.Body);
    }

    [Fact]
    public async Task SubmittedChangeRequestTellsPlatformWhichAssociationWaits()
    {
        _store.Add(TenantChangeNotice.EventType, JsonSerializer.Serialize(new { TenantId = TestData.TenantId, RequestId = Guid.NewGuid(), Status = "SUBMITTED" }));

        await Dispatch();
        var sent = Assert.Single(_store.Sent);

        Assert.Equal((TenantChangeNotice.ObjectType, TestData.TenantId, (Guid?)null), (sent.ObjectType, sent.ObjectId, sent.TenantId));
        Assert.Contains(_store.Tenant.LegalName, sent.Body);
        Assert.Equal((TestData.TenantId, "SA"), Assert.Single(_store.RecipientCalls));
    }

    [Fact]
    public async Task ApprovedChangeRequestTellsAssociation()
    {
        _store.Add(TenantChangeNotice.EventType, JsonSerializer.Serialize(new { TenantId = TestData.TenantId, RequestId = Guid.NewGuid(), Status = "APPROVED" }));

        await Dispatch();
        var sent = Assert.Single(_store.Sent);

        Assert.Equal(("Yêu cầu thay đổi thông tin đã được duyệt", TestData.TenantId), (sent.Title, sent.TenantId));
        Assert.Equal((TestData.TenantId, "AA"), Assert.Single(_store.RecipientCalls));
    }

    [Fact]
    public async Task SendsCurrentRenewalReminder()
    {
        var term = _store.Tenant.Subscriptions[0];
        term.EndsAt = _clock.Now.AddDays(1);
        _store.Add(SubscriptionRenewalNotice.EventType, JsonSerializer.Serialize(new { term.TenantId, term.SubscriptionId, term.EndsAt, Days = 1 }));

        await Dispatch();

        Assert.Equal(SubscriptionRenewalNotice.Topic, Assert.Single(_store.Sent).TopicCode);
    }
}
