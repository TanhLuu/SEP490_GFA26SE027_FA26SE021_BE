using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Maintenance.Commands.CloseExpiredSurveys;

namespace BizConnect.CommunityEvent.UnitTests.Features.Maintenance.Commands;

// FN-045-02 Open, close or cancel a survey
public sealed class CloseExpiredSurveysTests
{

    [Fact, UnitCase("FN-045-02", "UTCID03", "N", Pre = "Two OPEN surveys: one past its close time, one in the future", Input = "Close expired surveys",
        Return = "Only the expired survey CLOSED; 1 closed", Exception = "None")]
    public async Task FN045_02_UTCID03_ClosesOnlyExpiredOpenSurveys()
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
