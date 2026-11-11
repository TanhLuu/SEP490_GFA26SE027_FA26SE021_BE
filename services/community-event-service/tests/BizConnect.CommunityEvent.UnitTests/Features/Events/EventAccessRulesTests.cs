using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Events;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events;

// FN-048-01 View and register for events
public sealed class EventAccessRulesTests
{

    [Fact, UnitCase("FN-048-01", "UTCID13", "A", Pre = "MEMBERS_ONLY event; company membership not active", Input = "Check registration eligibility",
        Return = "Registration not allowed", Exception = "ForbiddenException")]
    public void FN048_01_UTCID13_RejectsInactiveMemberForPrivateEvent()
    {
        var e = TestData.Event(EventStatus.OPEN);
        e.Visibility = ContentVisibility.MEMBERS_ONLY;

        Assert.Throws<ForbiddenException>(() => EventAccessRules.EnsureEligible(e, new(TestData.Tenant, TestData.Account, TestData.Company, true, TestData.Membership, false)));
    }
}
