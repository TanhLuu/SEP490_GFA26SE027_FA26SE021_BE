using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveyTextAnswers;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Queries.GetSurveyTextAnswers;

public sealed class GetSurveyTextAnswersQueryHandlerTests
{
    private readonly SurveyStore store = new();
    private readonly ContentMembership membership = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public GetSurveyTextAnswersQueryHandlerTests() { requests.Returns(membership.Reader); }

    private Task<PageResult<SurveyTextAnswer>> Read(GetSurveyTextAnswersQuery request, CancellationToken ct = default) =>
        new GetSurveyTextAnswersQueryHandler(store, access, store).Handle(request, ct);

    [Fact]
    public async Task ReturnsTextAnswersWithoutIdentities()
    {
        var s = store.SeedSurvey(SurveyStatus.OPEN);
        var q = s.Questions.Single();
        store.AddResponse(SurveyResponseRules.Submit(s, TestData.Account, TestData.Company, [new(q.QuestionId, TextValue: "Useful")], TestData.Now));

        var result = await Read(new(TestData.Tenant, s.SurveyId, q.QuestionId, new()));

        Assert.Equal("Useful", Assert.Single(result.Items).Text);
        Assert.Equal(1, store.ReadLocks);
    }

    [Fact]
    public async Task RejectsUnknownQuestion()
    {
        var s = store.SeedSurvey();

        await Assert.ThrowsAsync<NotFoundException>(() => Read(new(TestData.Tenant, s.SurveyId, Guid.NewGuid(), new())));
    }

    [Fact]
    public async Task TextAnswersRequireSurveyReadPermission()
    {
        var s = store.SeedSurvey(SurveyStatus.OPEN);
        access.Failure = new ForbiddenException();

        await Assert.ThrowsAsync<ForbiddenException>(() => Read(new(TestData.Tenant, s.SurveyId, s.Questions.Single().QuestionId, new())));
        Assert.Equal(0, store.ReadLocks);
    }

    [Fact]
    public async Task PagesTextAnswers()
    {
        var s = store.SeedSurvey(SurveyStatus.OPEN);
        var q = s.Questions.Single();
        store.AddResponse(SurveyResponseRules.Submit(s, TestData.Account, TestData.Company, [new(q.QuestionId, TextValue: "First")], TestData.Now));
        store.AddResponse(SurveyResponseRules.Submit(s, Guid.NewGuid(), Guid.NewGuid(), [new(q.QuestionId, TextValue: "Second")], TestData.Now));

        var result = await Read(new(TestData.Tenant, s.SurveyId, q.QuestionId, new(2, 1)));

        Assert.Equal("Second", Assert.Single(result.Items).Text);
        Assert.Equal(2, result.TotalCount);
    }
}
