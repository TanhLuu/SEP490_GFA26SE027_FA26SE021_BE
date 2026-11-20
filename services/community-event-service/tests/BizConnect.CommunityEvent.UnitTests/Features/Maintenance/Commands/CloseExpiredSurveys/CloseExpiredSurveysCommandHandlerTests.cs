using BizConnect.CommunityEvent.Application.Features.Maintenance.Commands.CloseExpiredSurveys;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Maintenance.Commands.CloseExpiredSurveys;

public sealed class CloseExpiredSurveysCommandHandlerTests
{


    [Fact]
    public async Task ClosesOnlyExpiredOpenSurveys()
    {
        var store = new MaintenanceStore();
        var due = SurveyData.Survey(SurveyStatus.OPEN);
        due.ClosesAt = TestData.Now;
        var future = SurveyData.Survey(SurveyStatus.OPEN);
        store.Surveys.AddRange([due, future]);

        var result = await new CloseExpiredSurveysCommandHandler(store, new TestClock()).Handle(new(), default);

        Assert.Equal(1, result);
        Assert.Equal(SurveyStatus.CLOSED, due.Status);
        Assert.Equal(SurveyStatus.OPEN, future.Status);
    }
}
