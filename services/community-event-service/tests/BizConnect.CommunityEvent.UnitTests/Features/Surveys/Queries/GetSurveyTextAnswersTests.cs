using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveyTextAnswers;
using BizConnect.CommunityEvent.Application.Features.Surveys;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Queries;

// FN-045-04 View survey results
public sealed class GetSurveyTextAnswersTests
{
    private readonly SurveyStore store = new();
    private readonly ContentMembership membership = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public GetSurveyTextAnswersTests() { requests.Returns(membership.Reader); }

    private Task<PageResult<SurveyTextAnswer>> Read(GetSurveyTextAnswersQuery request, CancellationToken ct = default) =>
        new GetSurveyTextAnswersQueryHandler(store, access, store).Handle(request, ct);

    [Fact, UnitCase("FN-045-04", "UTCID02", "N", Pre = "Text answer 'Useful' submitted", Input = "Read text answers of the question",
        Return = "Answer text returned without respondent identity", Exception = "None")]
    public async Task FN045_04_UTCID02_ReturnsTextAnswersWithoutIdentities()
    {
        var s = store.SeedSurvey(SurveyStatus.OPEN);
        var q = s.Questions.Single();
        store.AddResponse(SurveyResponseRules.Submit(s, TestData.Account, TestData.Company, [new(q.QuestionId, TextValue: "Useful")], TestData.Now));

        var result = await Read(new(TestData.Tenant, s.SurveyId, q.QuestionId, new()));

        Assert.Equal("Useful", Assert.Single(result.Items).Text);
        Assert.Equal(1, store.ReadLocks);
    }

    [Fact, UnitCase("FN-045-04", "UTCID06", "A", Pre = "Survey exists", Input = "Read text answers of an unknown question",
        Return = "No answers returned", Exception = "NotFoundException")]
    public async Task FN045_04_UTCID06_RejectsUnknownQuestion()
    {
        var s = store.SeedSurvey();

        await Assert.ThrowsAsync<NotFoundException>(() => Read(new(TestData.Tenant, s.SurveyId, Guid.NewGuid(), new())));
    }

    [Fact, UnitCase("FN-045-04", "UTCID10", "A", Pre = "Caller lacks SURVEY_READ", Input = "GetSurveyTextAnswers",
        Return = "No answers read", Exception = "ForbiddenException")]
    public async Task FN045_04_UTCID10_TextAnswersRequireSurveyReadPermission()
    {
        var s = store.SeedSurvey(SurveyStatus.OPEN);
        access.Failure = new ForbiddenException();

        await Assert.ThrowsAsync<ForbiddenException>(() => Read(new(TestData.Tenant, s.SurveyId, s.Questions.Single().QuestionId, new())));
        Assert.Equal(0, store.ReadLocks);
    }

    [Fact, UnitCase("FN-045-04", "UTCID12", "B", Pre = "Two text answers stored", Input = "GetSurveyTextAnswers page 2 with page size 1",
        Return = "Exactly one answer on the page; total 2", Exception = "None")]
    public async Task FN045_04_UTCID12_PagesTextAnswers()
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
