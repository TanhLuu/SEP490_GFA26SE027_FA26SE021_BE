using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveyResults;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Surveys;
using BizConnect.CommunityEvent.Domain.Voting;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;
/// <summary>Additional FN-045/048 cases so each function meets the 100 test cases/KLOC norm.</summary>
public sealed partial class SurveyVotingTests
{
    private static SurveyAnswerInput Answer(Survey survey, decimal value) => new(survey.Questions.Single().QuestionId, NumberValue: value);
    // FN-045-02
    [Fact, UnitCase("FN-045-02", "UTCID07", "A", Pre = "Survey DRAFT whose closing time already passed", Input = "open at T0", Return = "Status stays DRAFT", Exception = "ArgumentException: Survey is not ready to open")]
    public void FN045_02_UTCID07_OpenAfterClosingTime()
    {
        var survey = Build.Survey(_tenant, closesAt: T0);
        Assert.Throws<ArgumentException>(() => SurveyRules.Open(survey, T0));
        Assert.Equal(SurveyStatus.DRAFT, survey.Status);
    }

    [Fact, UnitCase("FN-045-02", "UTCID08", "A", Pre = "Survey already OPEN", Input = "open again", Return = "Status OPEN", Exception = "SurveyStateException")]
    public void FN045_02_UTCID08_OpenTwice() => Assert.Throws<SurveyStateException>(() => SurveyRules.Open(Build.Survey(_tenant, open: true), T0));
    // FN-045-03
    [Fact, UnitCase("FN-045-03", "UTCID07", "A", Pre = "Survey OPEN with 1 question", Input = "two answers for the same question", Return = "No response", Exception = "ArgumentException: Invalid response answers")]
    public void FN045_03_UTCID07_DuplicateAnswer()
    {
        var survey = Build.Survey(_tenant, open: true);
        Assert.Throws<ArgumentException>(() => SurveyResponseRules.Submit(survey, Guid.NewGuid(), Guid.NewGuid(), [Answer(survey, 3), Answer(survey, 4)], T0));
    }

    [Fact, UnitCase("FN-045-03", "UTCID08", "B", Pre = "Rating range 1–5", Input = "rating=1 (minimum)", Return = "Response accepted with value 1")]
    public void FN045_03_UTCID08_MinimumRating()
    {
        var survey = Build.Survey(_tenant, open: true);
        Assert.Equal(1m, SurveyResponseRules.Submit(survey, Guid.NewGuid(), Guid.NewGuid(), [Answer(survey, 1)], T0).Answers.Single().NumberValue);
    }

    [Fact, UnitCase("FN-045-03", "UTCID09", "A", Pre = "Rating must be a whole number", Input = "rating=4.5", Return = "No response", Exception = "ArgumentException: Invalid response answers")]
    public void FN045_03_UTCID09_FractionalRating()
    {
        var survey = Build.Survey(_tenant, open: true);
        Assert.Throws<ArgumentException>(() => SurveyResponseRules.Submit(survey, Guid.NewGuid(), Guid.NewGuid(), [Answer(survey, 4.5m)], T0));
    }

    [Fact, UnitCase("FN-045-03", "UTCID10", "A", Pre = "Survey OPEN but scheduled from T0+1h", Input = "submit at T0", Return = "No response", Exception = "SurveyStateException")]
    public void FN045_03_UTCID10_BeforeOpensAt()
    {
        var survey = SurveyRules.Create(_tenant, Guid.NewGuid(), "Survey", null, false, T0.AddHours(1), T0.AddDays(1), [Build.AllMembers], [Rating], T0.AddHours(-1));
        SurveyRules.Open(survey, T0);
        Assert.Throws<SurveyStateException>(() => SurveyResponseRules.Submit(survey, Guid.NewGuid(), Guid.NewGuid(), [Answer(survey, 3)], T0));
    }

    // FN-045-04
    [Fact, UnitCase("FN-045-04", "UTCID05", "N", Pre = "Custom staff with COMMUNITY_SURVEY_READ", Input = "request results", Return = "TotalResponses = 2")]
    public async Task FN045_04_UTCID05_CustomStaffReads()
    {
        var(handler, _, survey) = Results(TestActor.Custom(_tenant, CommunityPermissions.SURVEY_READ));
        Assert.Equal(2, (await handler.Handle(new GetSurveyResultsQuery(_tenant, survey.SurveyId), default)).TotalResponses);
    }

    [Fact, UnitCase("FN-045-04", "UTCID06", "A", Pre = "Custom staff with COMMUNITY_SURVEY_MANAGE only", Input = "request results", Return = "No data", Exception = "ForbiddenException")]
    public async Task FN045_04_UTCID06_ManageWithoutRead()
    {
        var(handler, _, survey) = Results(TestActor.Custom(_tenant, CommunityPermissions.SURVEY_MANAGE));
        await Assert.ThrowsAsync<ForbiddenException>(() => handler.Handle(new GetSurveyResultsQuery(_tenant, survey.SurveyId), default));
    }

    [Fact, UnitCase("FN-045-04", "UTCID07", "A", Pre = "Association admin of tenant T2", Input = "request results of a T1 survey", Return = "No data", Exception = "ForbiddenException")]
    public async Task FN045_04_UTCID07_OtherTenantAdmin()
    {
        var(handler, _, survey) = Results(TestActor.Admin(Guid.NewGuid()));
        await Assert.ThrowsAsync<ForbiddenException>(() => handler.Handle(new GetSurveyResultsQuery(_tenant, survey.SurveyId), default));
    }

    [Fact, UnitCase("FN-045-04", "UTCID08", "A", Pre = "Visitor not signed in", Input = "request results", Return = "No data", Exception = "UnauthenticatedException")]
    public async Task FN045_04_UTCID08_Anonymous()
    {
        var(handler, _, survey) = Results(TestActor.Anonymous(_tenant));
        await Assert.ThrowsAsync<UnauthenticatedException>(() => handler.Handle(new GetSurveyResultsQuery(_tenant, survey.SurveyId), default));
    }

    [Fact, UnitCase("FN-045-04", "UTCID09", "B", Pre = "OPEN survey without any response", Input = "association admin requests results", Return = "TotalResponses = 0; average null")]
    public async Task FN045_04_UTCID09_NoResponses()
    {
        var store = new SurveyStore();
        var survey = Build.Survey(_tenant, open: true);
        store.Surveys.Add(survey);
        var result = await new GetSurveyResultsQueryHandler(store, store, new CommunityAccessAuthorizer(TestActor.Admin(_tenant)), new AudienceDirectory()).Handle(new GetSurveyResultsQuery(_tenant, survey.SurveyId), default);
        Assert.Equal(0, result.TotalResponses);
        Assert.Null(result.Questions.Single().Average);
    }

    // FN-046-02
    [Fact, UnitCase("FN-046-02", "UTCID07", "B", Pre = "Session OPEN from T0-1h", Input = "ballot 1 second before opensAt", Return = "No ballot", Exception = "VotingStateException")]
    public void FN046_02_UTCID07_BeforeOpen()
    {
        var session = OpenNow();
        Assert.Throws<VotingStateException>(() => VotingSessionRules.ValidateCast(session, session.Options.First().VotingOptionId, T0.AddHours(-1).AddSeconds(-1)));
    }

    [Fact, UnitCase("FN-046-02", "UTCID08", "A", Pre = "Session CLOSED", Input = "ballot for Option A", Return = "No ballot", Exception = "VotingStateException")]
    public void FN046_02_UTCID08_ClosedSession()
    {
        var session = Build.ClosedSession(Build.Voting());
        Assert.Throws<VotingStateException>(() => BallotRules.Create(session, session.Options.First().VotingOptionId, T0.AddMinutes(40)));
    }

    [Fact, UnitCase("FN-046-02", "UTCID09", "A", Pre = "Visitor not signed in", Input = "ParticipantAsync(T1)", Return = "No access", Exception = "UnauthenticatedException")]
    public async Task FN046_02_UTCID09_Anonymous()
    {
        var actor = TestActor.Anonymous(_tenant);
        await Assert.ThrowsAsync<UnauthenticatedException>(() => new VotingAccess(actor, new VotingGate(), new VotingMembers(Guid.NewGuid())).ParticipantAsync(_tenant, default));
    }

    [Fact, UnitCase("FN-046-02", "UTCID10", "N", Pre = "Voting feature now disabled; member M1 voted earlier", Input = "ParticipantAsync(T1, historicalRead=true)", Return = "Membership id M1 (history stays readable)")]
    public async Task FN046_02_UTCID10_HistoricalRead()
    {
        var membership = Guid.NewGuid();
        var actor = TestActor.Owner(_tenant);
        Assert.Equal(membership, await new VotingAccess(actor, new VotingGate(false), new VotingMembers(membership)).ParticipantAsync(_tenant, default, historicalRead: true));
    }

    // FN-046-03
    [Fact, UnitCase("FN-046-03", "UTCID06", "N", Pre = "Closed session, SUPERMAJORITY 66.67%", Input = "votes A=7, B=3", Return = "Option A qualifies (70% ≥ 66.67%)")]
    public void FN046_03_UTCID06_Supermajority() => Assert.Single(Calculate("SUPERMAJORITY_PERCENT", 66.67m, 7, 3).Decision!.QualifyingOptionIds);
    [Fact, UnitCase("FN-046-03", "UTCID07", "N", Pre = "Closed session, 10 eligible", Input = "votes A=3, B=1", Return = "A = 75%, B = 25%; turnout 40%")]
    public void FN046_03_UTCID07_Percentages()
    {
        var result = Calculate("HIGHEST_VOTES", null, 3, 1);
        Assert.Equal([75m, 25m], result.Options.Select(o => o.Percentage));
        Assert.Equal(40m, result.TurnoutPercentage);
    }

    [Fact, UnitCase("FN-046-03", "UTCID08", "A", Pre = "Session still OPEN", Input = "calculate with votes A=3", Return = "Recognized = false (only closed sessions are recognized)")]
    public void FN046_03_UTCID08_OpenNotRecognized()
    {
        var session = OpenNow();
        Assert.False(VotingResultCalculator.Calculate(session, 10, new Dictionary<Guid, long> { [session.Options.First().VotingOptionId] = 3 }).Recognized);
    }

    // FN-046-04
    [Fact, UnitCase("FN-046-04", "UTCID05", "A", Pre = "Session still DRAFT", Input = "publish", Return = "Not published", Exception = "VotingStateException")]
    public void FN046_04_UTCID05_PublishDraft() => Assert.Throws<VotingStateException>(() => VotingSessionRules.Publish(VotingSessionRules.Create(_tenant, Guid.NewGuid(), Build.Voting(visibility: VotingResultVisibility.PUBLISHED_AFTER_CLOSE), T0), T0));
    [Fact, UnitCase("FN-046-04", "UTCID06", "A", Pre = "Session CANCELLED", Input = "publish", Return = "Not published", Exception = "VotingStateException")]
    public void FN046_04_UTCID06_PublishCancelled()
    {
        var session = VotingSessionRules.Create(_tenant, Guid.NewGuid(), Build.Voting(visibility: VotingResultVisibility.PUBLISHED_AFTER_CLOSE), T0);
        VotingSessionRules.Cancel(session);
        Assert.Throws<VotingStateException>(() => VotingSessionRules.Publish(session, T0));
        Assert.Null(session.PublishedAt);
    }

    [Fact, UnitCase("FN-046-04", "UTCID07", "N", Pre = "Session CLOSED; visibility PUBLISHED_AFTER_CLOSE", Input = "publish at 17:40 +07:00", Return = "PublishedAt stored in UTC (10:40Z)")]
    public void FN046_04_UTCID07_PublishedAtUtc()
    {
        var session = Build.ClosedSession(Build.Voting(visibility: VotingResultVisibility.PUBLISHED_AFTER_CLOSE));
        var local = new DateTimeOffset(2026, 10, 31, 17, 40, 0, TimeSpan.FromHours(7));
        VotingSessionRules.Publish(session, local);
        Assert.Equal(TimeSpan.Zero, session.PublishedAt!.Value.Offset);
        Assert.Equal(local, session.PublishedAt);
    }
}
