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

    [Fact, UnitCase("FN-045-04", "UTCID03", "N", Pre = "Valid stored state", Input = "GetSurveyTextAnswers: returns Text Answers Without Identities",
        Return = "Returns Text Answers Without Identities", Exception = "None")]
    public async Task FN045_04_UTCID03_ReturnsTextAnswersWithoutIdentities()
    {
        var s = store.SeedSurvey(SurveyStatus.OPEN);
        var q = s.Questions.Single();
        store.AddResponse(SurveyResponseRules.Submit(s, TestData.Account, TestData.Company, [new(q.QuestionId, TextValue: "Useful")], TestData.Now));

        var result = await Read(new(TestData.Tenant, s.SurveyId, q.QuestionId, new()));

        Assert.Equal("Useful", Assert.Single(result.Items).Text);
        Assert.Equal(1, store.ReadLocks);
    }

    [Fact, UnitCase("FN-045-04", "UTCID04", "A", Pre = "Valid stored state", Input = "GetSurveyTextAnswers: rejects Unknown Question",
        Return = "No result; mutation is rejected", Exception = "NotFoundException")]
    public async Task FN045_04_UTCID04_RejectsUnknownQuestion()
    {
        var s = store.SeedSurvey();

        await Assert.ThrowsAsync<NotFoundException>(() => Read(new(TestData.Tenant, s.SurveyId, Guid.NewGuid(), new())));
    }
}
