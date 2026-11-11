using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Announcements.Commands.DispatchSurveyAnnouncement;
using BizConnect.CommunityEvent.Application.Features.Surveys;

namespace BizConnect.CommunityEvent.UnitTests.Features.Announcements.Commands;

// FN-045-02 Open, close or cancel a survey
public sealed class DispatchSurveyAnnouncementTests
{
    private readonly AnnouncementStore store = new();
    private readonly AnnouncementClient client = new();
    private readonly TestUnit unit = new();
    private readonly TestClock clock = new();

    [Fact, UnitCase("FN-045-02", "UTCID04", "N", Pre = "Survey OPEN; opened-survey announcement queued", Input = "Dispatch survey announcement",
        Return = "Survey audience notified; announcement PUBLISHED", Exception = "None")]
    public async Task FN045_02_UTCID04_DeliversAudienceAndCompletesPage()
    {
        var s = store.SeedSurvey(SurveyStatus.OPEN);
        var m = SurveyWorkflowRules.OpenedMessage(s, TestData.Now);
        store.Messages.Add(m);

        await new DispatchSurveyAnnouncementCommandHandler(store, store, new SurveyStore(), client, unit, clock).Handle(new(), default);

        Assert.Equal(TestData.Account, Assert.Single(Assert.Single(client.Notifications).Recipients));
        Assert.Equal(OutboxStatus.PUBLISHED, m.Status);
    }

    [Fact, UnitCase("FN-045-02", "UTCID06", "A", Pre = "Announcement queued for a survey that is now CLOSED", Input = "Dispatch survey announcement",
        Return = "Nobody notified; announcement closed as PUBLISHED", Exception = "None")]
    public async Task FN045_02_UTCID06_SuppressesClosedSurvey()
    {
        var s = store.SeedSurvey(SurveyStatus.CLOSED);
        var m = SurveyWorkflowRules.OpenedMessage(s, TestData.Now);
        store.Messages.Add(m);

        await new DispatchSurveyAnnouncementCommandHandler(store, store, new SurveyStore(), client, unit, clock).Handle(new(), default);

        Assert.Empty(client.Notifications);
        Assert.Equal(OutboxStatus.PUBLISHED, m.Status);
    }

}
