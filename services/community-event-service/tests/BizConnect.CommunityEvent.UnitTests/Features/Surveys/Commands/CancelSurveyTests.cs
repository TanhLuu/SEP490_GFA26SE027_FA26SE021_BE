using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Surveys.Commands.CancelSurvey;
using BizConnect.CommunityEvent.Application.Features.Surveys;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Commands;

// FN-045-02 Open, close or cancel a survey
public sealed class CancelSurveyTests
{
    private readonly SurveyStore store = new();
    private readonly ContentMembership membership = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public CancelSurveyTests() { requests.Returns(membership.Reader); }

    private Task<SurveyDto> Cancel(CancelSurveyCommand request, CancellationToken ct = default) =>
        new CancelSurveyCommandHandler(access, store).Handle(request, ct);

    [Fact, UnitCase("FN-045-02", "UTCID05", "A", Pre = "Survey already CANCELLED", Input = "Cancel it again",
        Return = "Nothing saved or queued", Exception = "SurveyStateException")]
    public async Task FN045_02_UTCID05_RejectsInvalidState()
    {
        var s = store.SeedSurvey(SurveyStatus.CANCELLED);

        await Assert.ThrowsAsync<SurveyStateException>(() => Cancel(new(TestData.Tenant, s.SurveyId)));
        Assert.Equal(0, store.Saves);
        Assert.Empty(unit.Messages);
    }
}
