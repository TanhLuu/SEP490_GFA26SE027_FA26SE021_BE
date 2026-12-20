using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveyResponses;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Surveys.Queries.GetSurveyResponses;

/// <summary>Anonymous surveys must never disclose respondents even when legacy data contains identities.</summary>
[Trait("Scope", "Core")]
public sealed class GetSurveyResponsesQueryHandlerTests
{
    private readonly SurveyStore store = new();
    private readonly TestAccess access = new();
    private readonly ParticipantDirectory names = new();
    private Task<PageResult<SurveyResponseDetail>> Read(Guid tenant, Guid survey, PageRequest? page = null) =>
        new GetSurveyResponsesQueryHandler(store, store, access, names).Handle(new(tenant, survey, page ?? new()), default);

    [Trait("Type", "N")]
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

    [Trait("Type", "A")]
    [Fact]
    public async Task AnonymousSurveyRejectsIdentityReadEvenWithLegacyIdentifiedRows()
    {
        var survey = store.SeedSurvey(SurveyStatus.OPEN, anonymous: true);
        store.AddResponse(new() { SurveyId = survey.SurveyId, AccountId = TestData.Account, CompanyId = TestData.Company });
        await Assert.ThrowsAsync<ForbiddenException>(() => Read(TestData.Tenant, survey.SurveyId));
    }
}
