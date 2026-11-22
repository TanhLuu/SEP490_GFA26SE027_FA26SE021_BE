using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveys;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Queries.GetSurveys;

public sealed class GetSurveysQueryHandlerTests
{
    private readonly SurveyStore store = new();
    private readonly TestAccess access = new();

    private Task<PageResult<SurveySummary>> List(string? status = null) =>
        new GetSurveysQueryHandler(store, access, new TestClock()).Handle(new(TestData.Tenant, new PageRequest(), status), default);

    [Fact]
    public async Task AdministratorSeesEverySurvey()
    {
        store.SeedSurvey();
        store.SeedSurvey(SurveyStatus.OPEN);

        Assert.Equal(2, (await List()).TotalCount);
        Assert.Null(store.LastReader);
        Assert.Equal(CommunityPermissions.SURVEY_READ, Assert.Single(access.Calls).Permission);
    }

    [Theory]
    [InlineData("OPEN")]
    [InlineData("SCHEDULED")]
    public async Task KnownStatusFilterIsPassedOn(string status)
    {
        await List(status);

        Assert.Equal(status, store.LastStatus);
    }

    [Fact]
    public Task UnknownStatusIsRejected() => Assert.ThrowsAsync<ArgumentException>(() => List("ARCHIVED"));

    [Fact]
    public Task MemberWithoutReadPermissionIsRefused()
    {
        access.Failure = new ForbiddenException();
        return Assert.ThrowsAsync<ForbiddenException>(() => List());
    }
}
