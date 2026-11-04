using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.Domain.Rules;
using BizConnect.Notification.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Domain;

/// <summary>Invariants checked before any notification row is saved; pure, no fakes.</summary>
public sealed class NotificationRulesTests
{
    [Fact, UnitCase("FN-055-02", "UTCID04", "A", Pre = "None", Input = "recipient UNREAD but with a read time", Return = "Refused",
        Exception = "ArgumentException")]
    public void FN055_02_UTCID04_UnreadRecipientWithReadTimeIsInvalid() =>
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(new NotificationRecipient
        {
            NotificationRecipientId = Guid.NewGuid(), NotificationId = Guid.NewGuid(), AccountId = Guid.NewGuid(),
            InAppStatus = RecipientStatus.UNREAD, ReadAt = TestData.T0, CreatedAt = TestData.T0
        }));

    [Fact, UnitCase("FN-057-02", "UTCID08", "A", Pre = "None", Input = "active version without an activation time", Return = "Refused",
        Exception = "ArgumentException")]
    public void FN057_02_UTCID08_ActiveVersionNeedsActivationTime()
    {
        var version = TestData.Version(TestData.Template(), 1, active: true);
        version.ActivatedAt = null;

        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(version));
    }
}
