using BizConnect.CommunityEvent.Application.Features.Surveys.Commands.CancelSurvey;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Commands.CancelSurvey;

public sealed class CancelSurveyCommandHandlerTests
{
    private readonly SurveyStore store = new();
    private readonly ContentMembership membership = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public CancelSurveyCommandHandlerTests() { requests.Returns(membership.Reader); }

    private Task<SurveyDto> Cancel(CancelSurveyCommand request, CancellationToken ct = default) =>
        new CancelSurveyCommandHandler(access, store).Handle(request, ct);

    [Fact]
    public async Task RejectsInvalidState()
    {
        var s = store.SeedSurvey(SurveyStatus.CANCELLED);

        await Assert.ThrowsAsync<SurveyStateException>(() => Cancel(new(TestData.Tenant, s.SurveyId)));
        Assert.Equal(0, store.Saves);
        Assert.Empty(unit.Messages);
    }
}
