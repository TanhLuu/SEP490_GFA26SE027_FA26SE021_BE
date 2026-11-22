using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveyResponses;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Queries.GetSurveyResponses;

public sealed class GetSurveyResponsesQueryHandlerTests
{
    private readonly SurveyStore store = new();
    private readonly TestAccess access = new();
    private readonly ParticipantDirectory names = new();
    private Task<PageResult<SurveyResponseDetail>> Read(Guid tenant, Guid survey, PageRequest? page = null) =>
        new GetSurveyResponsesQueryHandler(store, store, access, names).Handle(new(tenant, survey, page ?? new()), default);

    [Fact]
    public async Task IdentifiedResponseIncludesSenderCompanyTimeAndAnswers()
    {
        var survey = store.SeedSurvey(SurveyStatus.OPEN);
        var question = survey.Questions.Single();
        var response = SurveyResponseRules.Submit(survey, TestData.Account, TestData.Company,
            [new(question.QuestionId, TextValue: "Useful")], TestData.Now);
        store.AddResponse(response);
        var result = Assert.Single((await Read(TestData.Tenant, survey.SurveyId)).Items);
        Assert.Equal(TestData.Account, result.AccountId);
        Assert.Equal(TestData.Company, result.CompanyId);
        Assert.Equal("Business", result.CompanyName);
        Assert.Equal("Owner", result.AccountName);
        Assert.Equal(response.SubmittedAt, result.SubmittedAt);
        Assert.Equal("Useful", Assert.Single(result.Answers).TextValue);
    }

    [Fact]
    public async Task AnonymousSurveyRejectsIdentityReadEvenWithLegacyIdentifiedRows()
    {
        var survey = store.SeedSurvey(SurveyStatus.OPEN, anonymous: true);
        store.AddResponse(new() { SurveyId = survey.SurveyId, AccountId = TestData.Account, CompanyId = TestData.Company });
        await Assert.ThrowsAsync<ForbiddenException>(() => Read(TestData.Tenant, survey.SurveyId));
    }

    [Fact]
    public async Task MissingPermissionRejectsBeforeReadingAnySurvey()
    {
        var survey = store.SeedSurvey();
        access.Failure = new ForbiddenException();
        await Assert.ThrowsAsync<ForbiddenException>(() => Read(TestData.Tenant, survey.SurveyId));
        Assert.Equal(0, store.ReadLocks);
    }

    [Fact]
    public async Task OtherTenantCannotReadSurveyResponses()
    {
        var survey = store.SeedSurvey();
        await Assert.ThrowsAsync<NotFoundException>(() => Read(Guid.NewGuid(), survey.SurveyId));
    }

    [Fact]
    public async Task PagesResponsesAndDoesNotSubstituteCurrentOwnerForHistoricalSender()
    {
        var survey = store.SeedSurvey(SurveyStatus.OPEN);
        var question = survey.Questions.Single();
        store.AddResponse(SurveyResponseRules.Submit(survey, TestData.Account, TestData.Company,
            [new(question.QuestionId, TextValue: "Old")], TestData.Now.AddMinutes(-1)));
        var newAccount = Guid.NewGuid();
        store.AddResponse(SurveyResponseRules.Submit(survey, newAccount, TestData.Company,
            [new(question.QuestionId, TextValue: "New")], TestData.Now));
        var first = await Read(TestData.Tenant, survey.SurveyId, new(1, 1));
        Assert.Equal(2, first.TotalCount);
        Assert.Null(Assert.Single(first.Items).AccountName);
        var second = Assert.Single((await Read(TestData.Tenant, survey.SurveyId, new(2, 1))).Items);
        Assert.Equal("Owner", second.AccountName);
        Assert.Equal("Old", Assert.Single(second.Answers).TextValue);
    }
}
