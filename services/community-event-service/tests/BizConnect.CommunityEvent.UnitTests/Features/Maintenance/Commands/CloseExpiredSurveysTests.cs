using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Maintenance.Commands.CloseExpiredSurveys;

namespace BizConnect.CommunityEvent.UnitTests.Features.Maintenance.Commands;

// FN-049-04 Maintain lifecycle and read engagement evidence
public sealed class CloseExpiredSurveysTests
{

    [Fact, UnitCase("FN-049-04", "UTCID11", "N", Pre = "Valid stored state", Input = "CloseExpiredSurveys: closes Only Expired Open Surveys",
        Return = "Closes Only Expired Open Surveys", Exception = "None")]
    public async Task FN049_04_UTCID11_ClosesOnlyExpiredOpenSurveys()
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
