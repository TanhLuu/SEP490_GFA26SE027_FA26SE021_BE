using BizConnect.CommunityEvent.Application.Features.Surveys.Commands.CancelSurvey;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Commands.CancelSurvey;

/// <summary>Cancellation ends participation and preserves the cancellation reason.</summary>
[Trait("Scope", "Core")]
public sealed class CancelSurveyCommandHandlerTests
{
    private readonly SurveyStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();

    private Task<SurveyDto> Cancel(CancelSurveyCommand request, CancellationToken ct = default) =>
        new CancelSurveyCommandHandler(access, store, unit, clock).Handle(request, ct);

    [Trait("Type", "A")]
    [Fact]
    public async Task AnOpenSurveyNeedsAReasonAndItsAudienceIsTold()
    {
        var s = store.SeedSurvey(SurveyStatus.OPEN);

        await Assert.ThrowsAsync<InputValidationException>(() => Cancel(new(TestData.Tenant, s.SurveyId)));
        var result = await Cancel(new(TestData.Tenant, s.SurveyId, "Trùng khảo sát khác"));

        Assert.Equal(("CANCELLED", "Trùng khảo sát khác"), (result.Status, result.CancellationReason));
        Assert.Contains("SURVEY_UPDATED", Assert.Single(unit.Messages).Payload);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task ADraftIsCancelledWithoutReasonOrNotice()
    {
        var s = store.SeedSurvey(SurveyStatus.DRAFT);

        var result = await Cancel(new(TestData.Tenant, s.SurveyId));

        Assert.Equal("CANCELLED", result.Status);
        Assert.Empty(unit.Messages);
    }
}
