using System.Text.Json;
using BizConnect.PlatformTenant.Application.Features.SupportNotifications;
using BizConnect.PlatformTenant.Application.Features.SupportNotifications.Commands.DispatchSupportNotice;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportNotifications.Commands;

// FN-018-01 Send notices to the right party: receiving-account submissions (Super Admins) and decisions (association admins).
public sealed class PayoutAccountNoticeTests
{
    private readonly FakeSupportNotices _store = new();
    private readonly TestClock _clock = new();
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private Task<bool> Dispatch() => new DispatchSupportNoticeCommandHandler(_store, _store, _store, _store, _clock).Handle(new(), default);
    private Guid Queue(string action, string? last4 = "6789")
    {
        var account = Guid.NewGuid();
        _store.Add(PayoutAccountNotice.EventType, JsonSerializer.Serialize(new PayoutAccountNotice.Fact(_store.Tenant.TenantId, account, action, "Vietcombank", last4), Web));
        return account;
    }

    [Fact]
    public async Task SubmissionNotifiesSuperAdmins()
    {
        var account = Queue("SUBMITTED");

        Assert.True(await Dispatch());

        var sent = Assert.Single(_store.Sent);
        Assert.Equal((_store.Tenant.TenantId, "SA"), Assert.Single(_store.RecipientCalls));
        Assert.Equal(("TENANT_STATUS_CHANGED", PayoutAccountNotice.ObjectType, account, (Guid?)null), (sent.TopicCode, sent.ObjectType, sent.ObjectId, sent.TenantId));
        Assert.Contains(_store.Tenant.LegalName, sent.Body);
        Assert.Contains("Vietcombank ••••6789", sent.Body);
    }

    [Fact, UnitCase("FN-018-01", "UTCID17", "N", Pre = "Super Admin approved, rejected, locked and unlocked the account", Input = "Dispatch ticks",
        Return = "The association's admins are told each decision, scoped to the association")]
    public async Task FN018_01_UTCID17_DecisionNotifiesAssociationAdmins()
    {
        var titles = new[] { ("APPROVED", "Tài khoản nhận tiền đã được duyệt"), ("REJECTED", "Tài khoản nhận tiền bị từ chối"),
            ("LOCKED", "Tài khoản nhận tiền bị tạm khóa"), ("UNLOCKED", "Tài khoản nhận tiền đã được mở khóa") };
        foreach (var (action, _) in titles)
        {
            Queue(action);
            Assert.True(await Dispatch());
        }

        Assert.Equal(titles.Select(t => t.Item2), _store.Sent.Select(s => s.Title));
        Assert.All(_store.RecipientCalls, call => Assert.Equal((_store.Tenant.TenantId, "AA"), call));
        Assert.All(_store.Sent, sent => Assert.Equal(_store.Tenant.TenantId, sent.TenantId));
    }

    [Fact]
    public async Task UnknownActionIsNotSent()
    {
        Queue("DELETED");

        Assert.True(await Dispatch());

        Assert.Empty(_store.Sent);
        Assert.Equal(OutboxMessageStatus.FAILED, Assert.Single(_store.Rows).Status);
    }
}
