using BizConnect.CommunityEvent.Application.Features.Announcements.Commands.DispatchSurveyAnnouncement;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Announcements.Commands.DispatchSurveyAnnouncement;

public sealed class DispatchSurveyAnnouncementCommandHandlerTests
{
    private readonly AnnouncementStore store = new();
    private readonly AnnouncementClient client = new();
    private readonly TestUnit unit = new();
    private readonly TestClock clock = new();

    [Fact]
    public async Task DeliversAudienceAndCompletesPage()
    {
        var s = store.SeedSurvey(SurveyStatus.OPEN);
        var m = SurveyWorkflowRules.OpenedMessage(s, TestData.Now);
        store.Messages.Add(m);

        await new DispatchSurveyAnnouncementCommandHandler(store, store, new SurveyStore(), client, unit, clock).Handle(new(), default);

        Assert.Equal(TestData.Account, Assert.Single(Assert.Single(client.Notifications).Recipients));
        Assert.Equal(OutboxStatus.PUBLISHED, m.Status);
    }

    [Fact]
    public async Task NextPageStartsAfterTheLastCompanyReached()
    {
        var s = store.SeedSurvey(SurveyStatus.OPEN);
        store.Messages.Add(SurveyWorkflowRules.OpenedMessage(s, TestData.Now));
        var last = Guid.NewGuid();
        var members = new SurveyStore { AudiencePage = new([TestData.Company], [TestData.Account], true, last) };

        await new DispatchSurveyAnnouncementCommandHandler(store, store, members, client, unit, clock).Handle(new(), default);

        var next = System.Text.Json.JsonDocument.Parse(Assert.Single(unit.Messages).Payload).RootElement;
        Assert.Equal((2, last), (next.GetProperty("page").GetInt32(), next.GetProperty("after").GetGuid()));
    }

    [Fact]
    public async Task SuppressesClosedSurvey()
    {
        var s = store.SeedSurvey(SurveyStatus.CLOSED);
        var m = SurveyWorkflowRules.OpenedMessage(s, TestData.Now);
        store.Messages.Add(m);

        await new DispatchSurveyAnnouncementCommandHandler(store, store, new SurveyStore(), client, unit, clock).Handle(new(), default);

        Assert.Empty(client.Notifications);
        Assert.Equal(OutboxStatus.PUBLISHED, m.Status);
    }
}
