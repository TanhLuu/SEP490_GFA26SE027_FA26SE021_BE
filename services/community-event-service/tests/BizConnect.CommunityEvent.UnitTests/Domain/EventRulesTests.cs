using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.Exceptions;

namespace BizConnect.CommunityEvent.UnitTests.Domain;

// FN-047-01 Create and update event
public sealed class EventRulesTests
{
    [Fact, UnitCase("FN-047-01", "UTCID03", "A", Pre = "Valid stored state", Input = "EventRules: rejects Schedule Outside Event",
        Return = "No result; mutation is rejected", Exception = "InputValidationException")]
    public void FN047_01_UTCID03_RejectsScheduleOutsideEvent()
    {
        var config = TestData.EventConfig();

        Assert.Throws<InputValidationException>(() => EventRules.Create(TestData.Tenant, TestData.Account, config with { Schedule = [new("Agenda", config.StartsAt.AddMinutes(-1), config.EndsAt)] }, TestData.Now));
    }
}
