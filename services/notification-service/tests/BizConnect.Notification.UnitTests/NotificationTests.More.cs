using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.EmailDeliveries;
using BizConnect.Notification.Domain.Rules;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests;

/// <summary>Additional FN-055-02 and FN-057-02 cases so each function meets the 100 test cases/KLOC norm.</summary>
public sealed partial class NotificationTests
{
    private const string ResetBody = "<a href=\"{{actionUrl}}\">Reset</a> {{expiresAt}}";
    private static ActiveEmailTemplate Reset(string body = ResetBody, string subject = "Reset password")
        => new("ACCOUNT", Guid.NewGuid(), Guid.NewGuid(), "PASSWORD_RESET_EMAIL", subject, body);
    private static EmailDeliveryRequest ResetWith(params EmailVariable[] variables)
        => new(Guid.NewGuid(), "PASSWORD_RESET", Guid.NewGuid(), "owner@abc.vn", "Owner", variables, Guid.NewGuid());

    // FN-055-02
    [Fact, UnitCase("FN-055-02", "UTCID06", "A", Pre = "Notification id does not exist", Input = "mark it read",
        Return = "Nothing changed", Exception = "AdminFault 404 NOTIFICATION_NOT_FOUND")]
    public async Task FN055_02_UTCID06_Unknown()
        => Assert.Equal("NOTIFICATION_NOT_FOUND", await Fault(() => Notifications().MarkReadAsync(_me, Guid.NewGuid(), default)));

    [Fact, UnitCase("FN-055-02", "UTCID07", "B", Pre = "All own notifications already read", Input = "mark all read",
        Return = "0 updated")]
    public async Task FN055_02_UTCID07_NothingUnread()
    {
        _inbox.Add(_me, T0.AddMinutes(-1));
        Assert.Equal(0, await Notifications().MarkAllReadAsync(_me, default));
    }

    [Fact, UnitCase("FN-055-02", "UTCID08", "N", Pre = "3 own unread notifications", Input = "mark all read, then read unread count",
        Return = "Unread count 0; every ReadAt = T0")]
    public async Task FN055_02_UTCID08_CountAfterMarkAll()
    {
        _inbox.Add(_me); _inbox.Add(_me); _inbox.Add(_me);
        var service = Notifications();
        await service.MarkAllReadAsync(_me, default);
        Assert.Equal(0, await service.UnreadCountAsync(_me, default));
        Assert.All(_inbox.Rows, r => Assert.Equal(T0, r.View.ReadAt));
    }

    [Fact, UnitCase("FN-055-02", "UTCID09", "B", Pre = "Recipient row created at T0", Input = "status READ with ReadAt = T0-1m",
        Return = "Row rejected", Exception = "ArgumentException")]
    public void FN055_02_UTCID09_ReadBeforeCreated()
        => Assert.Throws<ArgumentException>(() => NotificationRules.Validate(new NotificationRecipient
        {
            NotificationRecipientId = Guid.NewGuid(), NotificationId = Guid.NewGuid(), AccountId = _me,
            InAppStatus = RecipientStatus.READ, CreatedAt = T0, ReadAt = T0.AddMinutes(-1)
        }));

    // FN-057-02
    [Fact, UnitCase("FN-057-02", "UTCID06", "N", Pre = "Version 2 not active", Input = "IsActive=false; ActivatedAt=null",
        Return = "Valid (drafts need no activation time)")]
    public void FN057_02_UTCID06_InactiveDraft() => Assert.Null(Record.Exception(() => NotificationRules.Validate(Version(false, null))));

    [Fact, UnitCase("FN-057-02", "UTCID07", "A", Pre = "Active reset template", Input = "actionUrl='http://bizconnect.vn/reset' (not HTTPS)",
        Return = "No email", Exception = "AdminFault 400 EMAIL_TEMPLATE_VARIABLE_INVALID")]
    public void FN057_02_UTCID07_HttpLink()
        => Assert.Equal("EMAIL_TEMPLATE_VARIABLE_INVALID", Assert.Throws<AdminFault>(() => new SafeTemplateRenderer().Render(Reset(),
            ResetWith(new("actionUrl", "http://bizconnect.vn/reset"), new("expiresAt", "2026-10-31 11:00")))).Code);

    [Fact, UnitCase("FN-057-02", "UTCID08", "A", Pre = "Active reset template", Input = "actionUrl with user info 'https://user@bizconnect.vn/reset'",
        Return = "No email", Exception = "AdminFault 400 EMAIL_TEMPLATE_VARIABLE_INVALID")]
    public void FN057_02_UTCID08_UserInfoLink()
        => Assert.Throws<AdminFault>(() => new SafeTemplateRenderer().Render(Reset(),
            ResetWith(new("actionUrl", "https://user@bizconnect.vn/reset"), new("expiresAt", "2026-10-31 11:00"))));

    [Fact, UnitCase("FN-057-02", "UTCID09", "A", Pre = "Active reset template needs expiresAt", Input = "variables without expiresAt",
        Return = "No email", Exception = "AdminFault 400 EMAIL_TEMPLATE_VARIABLE_INVALID")]
    public void FN057_02_UTCID09_MissingRequired()
        => Assert.Throws<AdminFault>(() => new SafeTemplateRenderer().Render(Reset(), ResetWith(new EmailVariable("actionUrl", "https://bizconnect.vn/reset?t=1"))));

    [Fact, UnitCase("FN-057-02", "UTCID10", "A", Pre = "Version body to activate", Input = "body contains <script>",
        Return = "Not activated", Exception = "AdminFault 400 EMAIL_TEMPLATE_INVALID")]
    public void FN057_02_UTCID10_ScriptMarkup()
        => Assert.Equal("EMAIL_TEMPLATE_INVALID", Assert.Throws<AdminFault>(() => SafeTemplateRenderer.ValidateMarkup("Reset", "<script>alert(1)</script>")).Code);

    [Fact, UnitCase("FN-057-02", "UTCID11", "A", Pre = "Version body to activate", Input = "body uses onclick attribute",
        Return = "Not activated", Exception = "AdminFault 400 EMAIL_TEMPLATE_INVALID")]
    public void FN057_02_UTCID11_EventAttribute()
        => Assert.Throws<AdminFault>(() => SafeTemplateRenderer.ValidateMarkup("Reset", "<a href=\"{{actionUrl}}\" onclick=\"x()\">Reset</a>"));

    [Fact, UnitCase("FN-057-02", "UTCID12", "A", Pre = "Version subject", Input = "subject contains {{actionUrl}}",
        Return = "Not activated", Exception = "AdminFault 400 EMAIL_TEMPLATE_INVALID")]
    public void FN057_02_UTCID12_LinkInSubject()
        => Assert.Throws<AdminFault>(() => SafeTemplateRenderer.ValidateMarkup("Open {{actionUrl}}", ResetBody));

    [Fact, UnitCase("FN-057-02", "UTCID13", "N", Pre = "Valid version body", Input = "href='{{actionUrl}}' on an anchor",
        Return = "Accepted (no exception)")]
    public void FN057_02_UTCID13_ValidMarkup()
        => Assert.Null(Record.Exception(() => SafeTemplateRenderer.ValidateMarkup("Reset password", ResetBody)));

    [Fact, UnitCase("FN-057-02", "UTCID14", "A", Pre = "Version 0", Input = "VersionNo = 0",
        Return = "Rejected", Exception = "ArgumentException")]
    public void FN057_02_UTCID14_VersionZero()
    {
        var version = Version(false, null);
        version.VersionNo = 0;
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(version));
    }
}
