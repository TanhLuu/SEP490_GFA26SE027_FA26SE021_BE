using BizConnect.CommunityEvent.Application.Features.Surveys.Commands.UpdateSurvey;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Commands.UpdateSurvey;

public sealed class UpdateSurveyCommandHandlerTests
{
    private readonly SurveyStore store = new();
    private readonly ContentMembership membership = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public UpdateSurveyCommandHandlerTests() { requests.Returns(membership.Reader); }

    private Task<SurveyDto> Update(UpdateSurveyCommand request, CancellationToken ct = default) =>
        new UpdateSurveyCommandHandler(store, access, membership).Handle(request, ct);

    [Fact]
    public async Task UpdatesDraftUnderLock()
    {
        var s = store.SeedSurvey();

        var result = await Update(new(TestData.Tenant, s.SurveyId, SurveyData.Request()with { Title = "Edited" }));

        Assert.Equal("Edited", result.Title);
        Assert.Equal("Edited", store.Surveys[0].Title);
        Assert.Equal(1, store.Saves);
    }
}
