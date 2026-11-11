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
    [Fact, UnitCase("FN-057-02", "UTCID02", "A", Pre = "None", Input = "active version without an activation time", Return = "Refused",
        Exception = "ArgumentException")]
    public void FN057_02_UTCID02_ActiveVersionNeedsActivationTime()
    {
        var version = TestData.Version(TestData.Template(), 1, active: true);
        version.ActivatedAt = null;

        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(version));
    }
}
