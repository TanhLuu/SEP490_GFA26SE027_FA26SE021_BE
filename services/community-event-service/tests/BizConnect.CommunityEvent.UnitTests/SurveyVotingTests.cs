using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveyResults;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.Surveys;
using BizConnect.CommunityEvent.Domain.Voting;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;
/// <summary>FN-045 surveys and FN-046 voting sessions.</summary>
public sealed partial class SurveyVotingTests
{
    private static readonly DateTimeOffset T0 = Time.T0;
    private readonly Guid _tenant = Guid.NewGuid();
    private static readonly SurveyQuestionInput Rating = new("Overall rating", SurveyQuestionType.RATING, true);
    private static readonly SurveyQuestionInput Comment = new("Comments", SurveyQuestionType.TEXT, false);
    // FN-045-01 Create and edit survey
    [Fact, UnitCase("FN-045-01", "UTCID01", "N", Pre = "Association admin of tenant T1", Input = "title='Post-event satisfaction'; 2 questions (RATING required, TEXT optional); ALL_MEMBERS", Return = "Survey in DRAFT with 2 questions")]
    public void FN045_01_UTCID01_Create()
    {
        var survey = Build.Survey(_tenant, questions: [Rating, Comment]);
        Assert.Equal(SurveyStatus.DRAFT, survey.Status);
        Assert.Equal(2, survey.Questions.Count);
    }

    [Fact, UnitCase("FN-045-01", "UTCID02", "A", Pre = "Association admin of tenant T1", Input = "opensAt=T0+2h; closesAt=T0+1h", Return = "No survey created", Exception = "ArgumentException")]
    public void FN045_01_UTCID02_ReversedWindow() => Assert.Throws<ArgumentException>(() => SurveyRules.Create(_tenant, Guid.NewGuid(), "Survey", null, false, T0.AddHours(2), T0.AddHours(1), [Build.AllMembers], [Rating], T0));
    [Fact, UnitCase("FN-045-01", "UTCID03", "A", Pre = "Association admin of tenant T1", Input = "audiences = ALL_MEMBERS + MEMBERSHIP_PACKAGE", Return = "No survey created", Exception = "ArgumentException")]
    public void FN045_01_UTCID03_MixedAudience() => Assert.Throws<ArgumentException>(() => SurveyRules.Create(_tenant, Guid.NewGuid(), "Survey", null, false, null, null, [Build.AllMembers, new SurveyAudienceInput(SurveyAudienceType.MEMBERSHIP_PACKAGE, Guid.NewGuid())], [Rating], T0));
    [Fact, UnitCase("FN-045-01", "UTCID04", "B", Pre = "Association admin of tenant T1", Input = "title length = 251", Return = "No survey created", Exception = "InputValidationException")]
    public void FN045_01_UTCID04_LongTitle() => Assert.Throws<InputValidationException>(() => SurveyRules.Create(_tenant, Guid.NewGuid(), new string ('t', 251), null, false, null, null, [Build.AllMembers], [Rating], T0));
    [Fact, UnitCase("FN-045-01", "UTCID05", "N", Pre = "Survey in DRAFT with 1 question", Input = "update: anonymous=true; 2 questions", Return = "Survey stays DRAFT; anonymous; 2 questions")]
    public void FN045_01_UTCID05_UpdateDraft()
    {
        var survey = Build.Survey(_tenant);
        SurveyRules.Update(survey, "Post-event satisfaction v2", "New description", true, T0.AddHours(1), T0.AddDays(2), [Build.AllMembers], [Rating, Comment]);
        Assert.True(survey.AnonymousResponse);
        Assert.Equal(2, survey.Questions.Count);
    }

    [Fact, UnitCase("FN-045-01", "UTCID06", "A", Pre = "Survey already OPEN", Input = "update questions", Return = "Structure unchanged", Exception = "SurveyStateException")]
    public void FN045_01_UTCID06_UpdateOpen() => Assert.Throws<SurveyStateException>(() => SurveyRules.Update(Build.Survey(_tenant, open: true), "New", null, false, null, T0.AddDays(2), [Build.AllMembers], [Comment]));
    // FN-045-02 Open, close and cancel survey
    [Fact, UnitCase("FN-045-02", "UTCID01", "N", Pre = "Survey DRAFT with 1 RATING question", Input = "open", Return = "Status OPEN")]
    public void FN045_02_UTCID01_Open() => Assert.Equal(SurveyStatus.OPEN, Build.Survey(_tenant, open: true).Status);
    [Fact, UnitCase("FN-045-02", "UTCID02", "A", Pre = "Survey DRAFT without questions", Input = "open", Return = "Status stays DRAFT", Exception = "ArgumentException")]
    public void FN045_02_UTCID02_OpenWithoutQuestions()
    {
        var survey = SurveyRules.Create(_tenant, Guid.NewGuid(), "Survey", null, true, T0.AddHours(1), T0.AddHours(2), [Build.AllMembers], [], T0);
        Assert.Throws<ArgumentException>(() => SurveyRules.Open(survey, T0));
    }

    [Fact, UnitCase("FN-045-02", "UTCID03", "N", Pre = "Survey OPEN", Input = "close at T0+30m", Return = "Status CLOSED")]
    public void FN045_02_UTCID03_Close()
    {
        var survey = Build.Survey(_tenant, open: true);
        SurveyRules.Close(survey, T0.AddMinutes(30));
        Assert.Equal(SurveyStatus.CLOSED, survey.Status);
    }

    [Fact, UnitCase("FN-045-02", "UTCID04", "N", Pre = "Survey OPEN", Input = "cancel", Return = "Status CANCELLED")]
    public void FN045_02_UTCID04_Cancel()
    {
        var survey = Build.Survey(_tenant, open: true);
        SurveyRules.Cancel(survey);
        Assert.Equal(SurveyStatus.CANCELLED, survey.Status);
    }

    [Fact, UnitCase("FN-045-02", "UTCID05", "A", Pre = "Survey still DRAFT", Input = "close", Return = "Status stays DRAFT", Exception = "SurveyStateException")]
    public void FN045_02_UTCID05_CloseDraft() => Assert.Throws<SurveyStateException>(() => SurveyRules.Close(Build.Survey(_tenant), T0));
    [Fact, UnitCase("FN-045-02", "UTCID06", "A", Pre = "Survey CLOSED", Input = "cancel", Return = "Status stays CLOSED", Exception = "SurveyStateException")]
    public void FN045_02_UTCID06_CancelClosed()
    {
        var survey = Build.Survey(_tenant, open: true);
        SurveyRules.Close(survey, T0);
        Assert.Throws<SurveyStateException>(() => SurveyRules.Cancel(survey));
    }

    // FN-045-03 Participate in survey
    [Fact, UnitCase("FN-045-03", "UTCID01", "N", Pre = "Survey OPEN, named responses", Input = "rating=5 at T0", Return = "Response with 1 answer, AccountId recorded")]
    public void FN045_03_UTCID01_Submit()
    {
        var survey = Build.Survey(_tenant, open: true);
        var account = Guid.NewGuid();
        var response = SurveyResponseRules.Submit(survey, account, Guid.NewGuid(), [new SurveyAnswerInput(survey.Questions.Single().QuestionId, NumberValue: 5)], T0);
        Assert.Equal(account, response.AccountId);
        Assert.Single(response.Answers);
    }

    [Fact, UnitCase("FN-045-03", "UTCID02", "N", Pre = "Survey OPEN, anonymous responses", Input = "rating=4", Return = "Response stored without AccountId/CompanyId")]
    public void FN045_03_UTCID02_Anonymous()
    {
        var survey = Build.Survey(_tenant, anonymous: true, open: true);
        var response = SurveyResponseRules.Submit(survey, Guid.NewGuid(), Guid.NewGuid(), [new SurveyAnswerInput(survey.Questions.Single().QuestionId, NumberValue: 4)], T0);
        Assert.Null(response.AccountId);
        Assert.Null(response.CompanyId);
    }

    [Fact, UnitCase("FN-045-03", "UTCID03", "A", Pre = "Survey OPEN with required RATING question", Input = "no answers", Return = "No response", Exception = "ArgumentException: Invalid response answers")]
    public void FN045_03_UTCID03_MissingRequired() => Assert.Throws<ArgumentException>(() => SurveyResponseRules.Submit(Build.Survey(_tenant, open: true), Guid.NewGuid(), Guid.NewGuid(), [], T0));
    [Fact, UnitCase("FN-045-03", "UTCID04", "B", Pre = "Survey OPEN", Input = "rating=6 (max is 5)", Return = "No response", Exception = "ArgumentException: Invalid response answers")]
    public void FN045_03_UTCID04_RatingAboveMax()
    {
        var survey = Build.Survey(_tenant, open: true);
        Assert.Throws<ArgumentException>(() => SurveyResponseRules.Submit(survey, Guid.NewGuid(), Guid.NewGuid(), [new SurveyAnswerInput(survey.Questions.Single().QuestionId, NumberValue: 6)], T0));
    }

    [Fact, UnitCase("FN-045-03", "UTCID05", "B", Pre = "Survey OPEN, closesAt = T0", Input = "submit exactly at closesAt", Return = "No response", Exception = "SurveyStateException")]
    public void FN045_03_UTCID05_AtClose()
    {
        var survey = Build.Survey(_tenant, open: true, closesAt: T0);
        Assert.Throws<SurveyStateException>(() => SurveyResponseRules.Submit(survey, Guid.NewGuid(), Guid.NewGuid(), [new SurveyAnswerInput(survey.Questions.Single().QuestionId, NumberValue: 3)], T0));
    }

    [Fact, UnitCase("FN-045-03", "UTCID06", "A", Pre = "Super admin without company scope", Input = "EnsureParticipant(T1)", Return = "No access", Exception = "ForbiddenException")]
    public void FN045_03_UTCID06_SuperAdmin()
    {
        var actor = new TestActor
        {
            TenantId = _tenant,
            Role = "SUPER_ADMIN",
            Scope = "PLATFORM",
            CompanyId = null
        };
        Assert.Throws<ForbiddenException>(() => new SurveyAccess(actor).EnsureParticipant(_tenant));
    }

    // FN-045-04 View survey results
    private (GetSurveyResultsQueryHandler Handler, SurveyStore Store, Survey Survey) Results(TestActor actor, AudienceDirectory? directory = null)
    {
        var store = new SurveyStore();
        var survey = Build.Survey(_tenant, open: true);
        store.Surveys.Add(survey);
        foreach (var rating in new[]
        {
            4m,
            5m
        }

        )
            store.AddResponse(SurveyResponseRules.Submit(survey, Guid.NewGuid(), Guid.NewGuid(), [new SurveyAnswerInput(survey.Questions.Single().QuestionId, NumberValue: rating)], T0));
        var companies = Enumerable.Range(0, 4).Select(_ => Guid.NewGuid()).ToArray();
        return (new GetSurveyResultsQueryHandler(store, store, new CommunityAccessAuthorizer(actor), directory ?? new AudienceDirectory(companies)), store, survey);
    }

    [Fact, UnitCase("FN-045-04", "UTCID01", "N", Pre = "Survey with 2 responses (4, 5); 4 eligible companies", Input = "association admin requests results", Return = "TotalResponses=2; average 4.5; EligibleCompanies=4")]
    public async Task FN045_04_UTCID01_Results()
    {
        var(handler, _, survey) = Results(TestActor.Admin(_tenant));
        var result = await handler.Handle(new GetSurveyResultsQuery(_tenant, survey.SurveyId), default);
        Assert.Equal(2, result.TotalResponses);
        Assert.Equal(4.5, result.Questions.Single().Average);
        Assert.Equal(4, result.EligibleCompanies);
    }

    [Fact, UnitCase("FN-045-04", "UTCID02", "A", Pre = "Company directory unavailable", Input = "association admin requests results", Return = "TotalResponses=2; EligibleCompanies=null (historical answers still readable)")]
    public async Task FN045_04_UTCID02_DirectoryDown()
    {
        var(handler, _, survey) = Results(TestActor.Admin(_tenant), new AudienceDirectory { Unavailable = true });
        var result = await handler.Handle(new GetSurveyResultsQuery(_tenant, survey.SurveyId), default);
        Assert.Equal(2, result.TotalResponses);
        Assert.Null(result.EligibleCompanies);
    }

    [Fact, UnitCase("FN-045-04", "UTCID03", "A", Pre = "Survey id does not exist in tenant", Input = "random surveyId", Return = "No data", Exception = "NotFoundException")]
    public async Task FN045_04_UTCID03_NotFound() => await Assert.ThrowsAsync<NotFoundException>(() => Results(TestActor.Admin(_tenant)).Handler.Handle(new GetSurveyResultsQuery(_tenant, Guid.NewGuid()), default));
    [Fact, UnitCase("FN-045-04", "UTCID04", "A", Pre = "Business owner of tenant T1", Input = "request results", Return = "No data", Exception = "ForbiddenException")]
    public async Task FN045_04_UTCID04_OwnerForbidden()
    {
        var(handler, _, survey) = Results(TestActor.Owner(_tenant));
        await Assert.ThrowsAsync<ForbiddenException>(() => handler.Handle(new GetSurveyResultsQuery(_tenant, survey.SurveyId), default));
    }

    // FN-046-01 Create and manage voting session lifecycle
    [Fact, UnitCase("FN-046-01", "UTCID01", "N", Pre = "Association admin of tenant T1", Input = "2 options; HIGHEST_VOTES; INTERNAL_ONLY", Return = "Session in DRAFT with 2 options")]
    public void FN046_01_UTCID01_Create()
    {
        var session = VotingSessionRules.Create(_tenant, Guid.NewGuid(), Build.Voting(), T0);
        Assert.Equal(VotingSessionStatus.DRAFT, session.Status);
        Assert.Equal(2, session.Options.Count);
    }

    [Fact, UnitCase("FN-046-01", "UTCID02", "A", Pre = "Association admin of tenant T1", Input = "options 'Agree', 'Agree'", Return = "No session", Exception = "InputValidationException VOTING_OPTIONS_DUPLICATE")]
    public void FN046_01_UTCID02_DuplicateOptions() => Assert.Equal("VOTING_OPTIONS_DUPLICATE", Assert.Throws<InputValidationException>(() => VotingSessionRules.Create(_tenant, Guid.NewGuid(), Build.Voting(options: [new VotingOptionInput("Agree"), new VotingOptionInput("Agree")]), T0)).Code);
    [Fact, UnitCase("FN-046-01", "UTCID03", "B", Pre = "Association admin of tenant T1", Input = "SUPERMAJORITY_PERCENT threshold=100.01", Return = "No session", Exception = "InputValidationException VOTING_THRESHOLD_INVALID")]
    public void FN046_01_UTCID03_ThresholdAbove100() => Assert.Equal("VOTING_THRESHOLD_INVALID", Assert.Throws<InputValidationException>(() => VotingSessionRules.ValidateDecision("SUPERMAJORITY_PERCENT", 100.01m)).Code);
    [Fact, UnitCase("FN-046-01", "UTCID04", "B", Pre = "Association admin of tenant T1", Input = "SUPERMAJORITY_PERCENT threshold=66.67; turnout=100", Return = "Session DRAFT; threshold 66.67; turnout 100")]
    public void FN046_01_UTCID04_SupermajorityBoundary()
    {
        var session = VotingSessionRules.Create(_tenant, Guid.NewGuid(), Build.Voting("SUPERMAJORITY_PERCENT", 66.67m, 100m), T0);
        Assert.Equal(66.67m, session.ThresholdPercent);
        Assert.Equal(100m, session.MinimumTurnoutPercent);
    }

    [Fact, UnitCase("FN-046-01", "UTCID05", "N", Pre = "Session DRAFT", Input = "open with voters [M1, M1] (duplicate membership)", Return = "Status OPEN; eligibility snapshot has 1 voter")]
    public void FN046_01_UTCID05_OpenDeduplicates()
    {
        var session = VotingSessionRules.Create(_tenant, Guid.NewGuid(), Build.Voting(), T0);
        var member = Guid.NewGuid();
        Assert.Single(VotingSessionRules.Open(session, [member, member], T0));
        Assert.Equal(VotingSessionStatus.OPEN, session.Status);
    }

    [Fact, UnitCase("FN-046-01", "UTCID06", "A", Pre = "Session already OPEN", Input = "update configuration", Return = "Configuration unchanged", Exception = "VotingStateException")]
    public void FN046_01_UTCID06_UpdateOpen()
    {
        var session = VotingSessionRules.Create(_tenant, Guid.NewGuid(), Build.Voting(), T0);
        VotingSessionRules.Open(session, [Guid.NewGuid()], T0);
        Assert.Throws<VotingStateException>(() => VotingSessionRules.Update(session, Build.Voting()));
    }

    [Fact, UnitCase("FN-046-01", "UTCID07", "N", Pre = "Session OPEN", Input = "close at T0+30m", Return = "Status CLOSED; ClosedAt set")]
    public void FN046_01_UTCID07_Close()
    {
        var session = Build.ClosedSession(Build.Voting());
        Assert.Equal(VotingSessionStatus.CLOSED, session.Status);
        Assert.NotNull(session.ClosedAt);
    }

    [Fact, UnitCase("FN-046-01", "UTCID08", "A", Pre = "Session already CANCELLED", Input = "cancel again", Return = "Status stays CANCELLED", Exception = "VotingStateException")]
    public void FN046_01_UTCID08_CancelTwice()
    {
        var session = VotingSessionRules.Create(_tenant, Guid.NewGuid(), Build.Voting(), T0);
        VotingSessionRules.Cancel(session);
        Assert.Throws<VotingStateException>(() => VotingSessionRules.Cancel(session));
    }

    // FN-046-02 Cast vote and view participation status
    private VotingSession OpenNow()
    {
        var session = VotingSessionRules.Create(_tenant, Guid.NewGuid(), Build.Voting(opens: T0.AddHours(-1), closes: T0.AddHours(1)), T0.AddHours(-2));
        VotingSessionRules.Open(session, [Guid.NewGuid()], T0.AddHours(-1));
        return session;
    }

    [Fact, UnitCase("FN-046-02", "UTCID01", "N", Pre = "Session OPEN from T0-1h to T0+1h", Input = "ballot for Option A at T0", Return = "Ballot created for Option A")]
    public void FN046_02_UTCID01_Cast()
    {
        var session = OpenNow();
        var option = session.Options.First().VotingOptionId;
        Assert.Equal(option, BallotRules.Create(session, option, T0).VotingOptionId);
    }

    [Fact, UnitCase("FN-046-02", "UTCID02", "B", Pre = "Session OPEN, closesAt = T0+1h", Input = "ballot exactly at closesAt", Return = "No ballot", Exception = "VotingStateException")]
    public void FN046_02_UTCID02_AtClose()
    {
        var session = OpenNow();
        Assert.Throws<VotingStateException>(() => VotingSessionRules.ValidateCast(session, session.Options.First().VotingOptionId, T0.AddHours(1)));
    }

    [Fact, UnitCase("FN-046-02", "UTCID03", "A", Pre = "Session OPEN", Input = "option id not in session", Return = "No ballot", Exception = "ArgumentException: Invalid voting option")]
    public void FN046_02_UTCID03_ForeignOption() => Assert.Throws<ArgumentException>(() => VotingSessionRules.ValidateCast(OpenNow(), Guid.NewGuid(), T0));
    [Fact, UnitCase("FN-046-02", "UTCID04", "N", Pre = "Business owner with active membership M1; voting feature enabled", Input = "ParticipantAsync(T1)", Return = "Membership id M1")]
    public async Task FN046_02_UTCID04_Participant()
    {
        var membership = Guid.NewGuid();
        var actor = TestActor.Owner(_tenant);
        Assert.Equal(membership, await new VotingAccess(actor, new VotingGate(), new VotingMembers(membership)).ParticipantAsync(_tenant, default));
    }

    [Fact, UnitCase("FN-046-02", "UTCID05", "A", Pre = "Voting feature disabled for tenant package", Input = "ParticipantAsync(T1)", Return = "No access", Exception = "ForbiddenException")]
    public async Task FN046_02_UTCID05_FeatureDisabled()
    {
        var actor = TestActor.Owner(_tenant);
        await Assert.ThrowsAsync<ForbiddenException>(() => new VotingAccess(actor, new VotingGate(false), new VotingMembers(Guid.NewGuid())).ParticipantAsync(_tenant, default));
    }

    [Fact, UnitCase("FN-046-02", "UTCID06", "A", Pre = "Business owner without an active membership", Input = "ParticipantAsync(T1)", Return = "No access", Exception = "ForbiddenException")]
    public async Task FN046_02_UTCID06_NoMembership()
    {
        var actor = TestActor.Owner(_tenant);
        await Assert.ThrowsAsync<ForbiddenException>(() => new VotingAccess(actor, new VotingGate(), new VotingMembers(Guid.Empty)).ParticipantAsync(_tenant, default));
    }

    // FN-046-03 View aggregated results
    private static VotingResults Calculate(string rule, decimal? threshold, long a, long b, long eligible = 10, decimal? turnout = null)
    {
        var session = Build.ClosedSession(Build.Voting(rule, threshold, turnout));
        var options = session.Options.OrderBy(o => o.SortOrder).ThenBy(o => o.VotingOptionId).ToArray();
        return VotingResultCalculator.Calculate(session, eligible, new Dictionary<Guid, long> { [options[0].VotingOptionId] = a, [options[1].VotingOptionId] = b });
    }

    [Fact, UnitCase("FN-046-03", "UTCID01", "N", Pre = "Closed session, minimum turnout 50%, 10 eligible", Input = "votes A=4, B=1", Return = "Turnout 50%; quorum reached; recognized; Option A wins")]
    public void FN046_03_UTCID01_Recognized()
    {
        var result = Calculate("HIGHEST_VOTES", null, 4, 1, turnout: 50m);
        Assert.Equal(50m, result.TurnoutPercentage);
        Assert.True(result.Recognized);
        Assert.Single(result.Decision!.QualifyingOptionIds);
    }

    [Fact, UnitCase("FN-046-03", "UTCID02", "A", Pre = "Closed session, minimum turnout 50%, 10 eligible", Input = "votes A=4, B=0", Return = "Quorum not reached; not recognized")]
    public void FN046_03_UTCID02_NoQuorum()
    {
        var result = Calculate("HIGHEST_VOTES", null, 4, 0, turnout: 50m);
        Assert.False(result.QuorumReached);
        Assert.False(result.Recognized);
    }

    [Fact, UnitCase("FN-046-03", "UTCID03", "B", Pre = "Closed session, HIGHEST_VOTES", Input = "votes A=5, B=5", Return = "Decision is a tie")]
    public void FN046_03_UTCID03_Tie() => Assert.True(Calculate("HIGHEST_VOTES", null, 5, 5).Decision!.IsTie);
    [Fact, UnitCase("FN-046-03", "UTCID04", "B", Pre = "Closed session, SIMPLE_MAJORITY", Input = "votes A=5, B=5 (exactly half)", Return = "No qualifying option")]
    public void FN046_03_UTCID04_HalfIsNotMajority() => Assert.Empty(Calculate("SIMPLE_MAJORITY", null, 5, 5).Decision!.QualifyingOptionIds);
    [Fact, UnitCase("FN-046-03", "UTCID05", "B", Pre = "Closed session with 0 eligible voters", Input = "votes A=0, B=0", Return = "Turnout 0%; not recognized")]
    public void FN046_03_UTCID05_NoEligible()
    {
        var result = Calculate("HIGHEST_VOTES", null, 0, 0, eligible: 0);
        Assert.Equal(0m, result.TurnoutPercentage);
        Assert.False(result.Recognized);
    }

    // FN-046-04 Publish voting results
    [Fact, UnitCase("FN-046-04", "UTCID01", "N", Pre = "Session CLOSED; visibility PUBLISHED_AFTER_CLOSE", Input = "publish at T0+40m", Return = "PublishedAt = T0+40m")]
    public void FN046_04_UTCID01_Publish()
    {
        var session = Build.ClosedSession(Build.Voting(visibility: VotingResultVisibility.PUBLISHED_AFTER_CLOSE));
        VotingSessionRules.Publish(session, T0.AddMinutes(40));
        Assert.Equal(T0.AddMinutes(40), session.PublishedAt);
    }

    [Fact, UnitCase("FN-046-04", "UTCID02", "A", Pre = "Session still OPEN", Input = "publish", Return = "Not published", Exception = "VotingStateException")]
    public void FN046_04_UTCID02_PublishOpen()
    {
        var session = VotingSessionRules.Create(_tenant, Guid.NewGuid(), Build.Voting(visibility: VotingResultVisibility.PUBLISHED_AFTER_CLOSE), T0);
        VotingSessionRules.Open(session, [Guid.NewGuid()], T0);
        Assert.Throws<VotingStateException>(() => VotingSessionRules.Publish(session, T0.AddMinutes(10)));
    }

    [Fact, UnitCase("FN-046-04", "UTCID03", "A", Pre = "Session CLOSED; visibility INTERNAL_ONLY", Input = "publish", Return = "Not published", Exception = "VotingStateException")]
    public void FN046_04_UTCID03_InternalOnly() => Assert.Throws<VotingStateException>(() => VotingSessionRules.Publish(Build.ClosedSession(Build.Voting()), T0.AddHours(1)));
    [Fact, UnitCase("FN-046-04", "UTCID04", "B", Pre = "Results already published once", Input = "publish again", Return = "PublishedAt unchanged", Exception = "VotingStateException")]
    public void FN046_04_UTCID04_PublishTwice()
    {
        var session = Build.ClosedSession(Build.Voting(visibility: VotingResultVisibility.PUBLISHED_AFTER_CLOSE));
        VotingSessionRules.Publish(session, T0.AddMinutes(40));
        Assert.Throws<VotingStateException>(() => VotingSessionRules.Publish(session, T0.AddMinutes(50)));
        Assert.Equal(T0.AddMinutes(40), session.PublishedAt);
    }
}
