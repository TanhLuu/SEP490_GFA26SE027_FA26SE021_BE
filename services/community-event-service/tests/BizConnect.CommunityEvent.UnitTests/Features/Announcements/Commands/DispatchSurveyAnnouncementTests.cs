using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Announcements.Commands.DispatchSurveyAnnouncement;
using BizConnect.CommunityEvent.Application.Features.Surveys;

namespace BizConnect.CommunityEvent.UnitTests.Features.Announcements.Commands;

// FN-043-04 Deliver community announcements and lifecycle notices
public sealed class DispatchSurveyAnnouncementTests
{
    private readonly AnnouncementStore store = new();
    private readonly AnnouncementClient client = new();
    private readonly TestUnit unit = new();
    private readonly TestClock clock = new();

    [Fact, UnitCase("FN-043-04", "UTCID06", "N", Pre = "Valid stored state", Input = "DispatchSurveyAnnouncement: delivers Audience And Completes Page",
        Return = "Delivers Audience And Completes Page", Exception = "None")]
    public async Task FN043_04_UTCID06_DeliversAudienceAndCompletesPage()
    {
        var s = store.SeedSurvey(SurveyStatus.OPEN);
        var m = SurveyWorkflowRules.OpenedMessage(s, TestData.Now);
        store.Messages.Add(m);

        await new DispatchSurveyAnnouncementCommandHandler(store, store, new SurveyStore(), client, unit, clock).Handle(new(), default);

        Assert.Equal(TestData.Account, Assert.Single(Assert.Single(client.Notifications).Recipients));
        Assert.Equal(OutboxStatus.PUBLISHED, m.Status);
    }
}
