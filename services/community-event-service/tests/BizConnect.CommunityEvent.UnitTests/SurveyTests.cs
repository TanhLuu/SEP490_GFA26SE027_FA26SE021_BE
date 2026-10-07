using System.Security.Claims;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Content;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Application.Surveys;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Surveys;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

public sealed class SurveyTests
{
    private static readonly Guid Tenant = Guid.NewGuid(), Account = Guid.NewGuid(), Company = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 10, 6, 10, 0, 0, TimeSpan.FromHours(7));
    private static Survey Draft(bool anonymous = false, SurveyAudienceInput[]? audiences = null, SurveyQuestionInput[]? questions = null) =>
        Survey.Create(Tenant, Account, "Survey", null, anonymous, null, null,
            audiences ?? [new("ALL_MEMBERS")], questions ?? [new("Feedback", "TEXT", true)], Now);
    private static ClaimsCurrentActor Actor(string role, Guid? tenant = null, bool permission = false, string scope = "TENANT")
    {
        var claims = new List<Claim> { new("sub", Account.ToString()), new("company_id", Company.ToString()),
            new("tenant_id", (tenant ?? Tenant).ToString()), new("role", role), new("scope_type", scope) };
        if (permission) claims.Add(new("permission", CommunityPermissions.SURVEY_MANAGE));
        return new(new ClaimsPrincipal(new ClaimsIdentity(claims, "test")));
    }

    [Fact]
    public void LifecycleAndTimeWindowAreExplicitAndTerminal()
    {
        var survey = Draft();
        Assert.Throws<SurveyStateException>(() => survey.Close(Now));
        survey.Open(Now);
        Assert.Equal("OPEN", survey.Status);
        Assert.Equal(Now.ToUniversalTime(), survey.OpensAt);
        Assert.True(survey.AcceptsResponses(Now));
        survey.Close(Now.AddHours(1));
        Assert.Equal("CLOSED", survey.Status);
        Assert.Equal(Now.AddHours(1), survey.ClosesAt);
        Assert.Throws<SurveyStateException>(() => survey.Open(Now.AddHours(2)));
        Assert.Throws<SurveyStateException>(() => survey.Cancel());
        foreach (var openFirst in new[] { false, true })
        {
            var cancelled = Draft();
            if (openFirst) cancelled.Open(Now);
            cancelled.Cancel();
            Assert.False(cancelled.AcceptsResponses(Now));
            Assert.Throws<SurveyStateException>(() => cancelled.Open(Now));
        }
        var future = Survey.Create(Tenant, Account, "Future", null, false, Now.AddHours(1), Now.AddHours(2),
            [new("ALL_MEMBERS")], [new("Text", "TEXT", true)], Now);
        future.Open(Now);
        Assert.False(future.AcceptsResponses(Now));
        Assert.True(future.AcceptsResponses(Now.AddHours(1)));
        Assert.False(future.AcceptsResponses(Now.AddHours(2)));
    }

    [Fact]
    public void OpenRequiresAudienceQuestionsAndUsableChoices()
    {
        foreach (var survey in new[]
        {
            Draft(audiences: []), Draft(questions: []),
            Draft(questions: [new("Choice", "SINGLE_CHOICE", true)]),
            Draft(questions: [new("Choice", "MULTIPLE_CHOICE", true, Options: [new("Only one")])])
        })
            Assert.Throws<ArgumentException>(() => survey.Open(Now));
    }

    [Fact]
    public void AudienceConfigurationEnforcesNullabilityAndCombination()
    {
        foreach (var invalid in new SurveyAudienceInput[][]
        {
            [new("ALL_MEMBERS", Company)], [new("COMPANY")], [new("ACCOUNT", Account)],
            [new("MEMBERSHIP_TIER", Guid.Empty)], [new("ALL_MEMBERS"), new("COMPANY", Company)],
            [new("COMPANY", Company), new("COMPANY", Company)]
        })
            Assert.Throws<ArgumentException>(() => Draft(audiences: invalid));
        Assert.Equal(3, Draft(audiences: [new("COMPANY", Company), new("MEMBERSHIP_TIER", Guid.NewGuid()),
            new("ORGANIZATION_UNIT", Guid.NewGuid())]).Audiences.Count);
    }

    [Fact]
    public void QuestionnaireOptionsAreRelationalAndFrozenAfterOpening()
    {
        foreach (var type in new[] { "TEXT", "NUMBER", "RATING" })
            Assert.Throws<ArgumentException>(() => Draft(questions: [new("Question", type, true, Options: [new("Invalid")])]));
        var survey = Draft(questions: [new("Choice", "SINGLE_CHOICE", true, Options: [new("A"), new("B")])]);
        survey.Update("Revised", null, true, null, null, [new("ALL_MEMBERS")], [new("Question", "TEXT", true)]);
        survey.Open(Now);
        Assert.Throws<SurveyStateException>(() => survey.Update("Changed", null, false, null, null, [], []));
        survey.Close(Now);
        Assert.Throws<SurveyStateException>(() => survey.Update("Changed", null, false, null, null, [], []));
    }

    [Fact]
    public void MixedAnswersEnforceRequiredTypesAndQuestionOptionOwnership()
    {
        var survey = Draft(questions: [new("Text", "TEXT", true), new("Number", "NUMBER", true), new("Rating", "RATING", true),
            new("Single", "SINGLE_CHOICE", true, Options: [new("A"), new("B")]),
            new("Multiple", "MULTIPLE_CHOICE", true, Options: [new("A"), new("B")]), new("Optional", "TEXT", false)]);
        survey.Open(Now);
        var q = survey.Questions.ToArray();
        SurveyAnswerInput[] valid = [new(q[0].QuestionId, "Feedback"), new(q[1].QuestionId, NumberValue: 42.1234m),
            new(q[2].QuestionId, NumberValue: -7.25m),
            new(q[3].QuestionId, OptionIds: [q[3].Options.First().OptionId]),
            new(q[4].QuestionId, OptionIds: q[4].Options.Select(o => o.OptionId).ToArray())];
        Assert.Equal(5, SurveyResponse.Submit(survey, Account, Company, valid, Now).Answers.Count);
        Assert.Throws<ArgumentException>(() => SurveyResponse.Submit(survey, Account, Company, valid.Skip(1).ToArray(), Now));
        var bad = new[] { valid[0] with { TextValue = " " }, valid[1] with { TextValue = "also text" },
            valid[1] with { NumberValue = decimal.MinValue }, valid[1] with { NumberValue = 0.00001m },
            valid[2] with { NumberValue = null }, valid[3] with { OptionIds = [q[4].Options.First().OptionId] },
            valid[4] with { OptionIds = [q[4].Options.First().OptionId, q[4].Options.First().OptionId] },
            valid[0] with { QuestionId = Guid.NewGuid() } };
        foreach (var answer in bad)
        {
            var attempt = valid.Where(x => x.QuestionId != answer.QuestionId).Append(answer).ToArray();
            Assert.Throws<ArgumentException>(() => SurveyResponse.Submit(survey, Account, Company, attempt, Now));
        }
    }

    [Fact]
    public void AnonymousModelDiscardsBothIdentitiesWithoutHidingThemElsewhere()
    {
        foreach (var anonymous in new[] { true, false })
        {
            var survey = Draft(anonymous);
            survey.Open(Now);
            var response = SurveyResponse.Submit(survey, Account, Company,
                [new(survey.Questions.Single().QuestionId, "Feedback")], Now);
            Assert.Equal(anonymous ? (Guid?)null : Account, response.AccountId);
            Assert.Equal(anonymous ? (Guid?)null : Company, response.CompanyId);
            Assert.Equal("Feedback", Assert.Single(response.Answers).TextValue);
        }
    }

    [Fact]
    public void ManagementAuthorizationDoesNotElevateTenantUnitOrBusinessOwner()
    {
        new CommunityAccessAuthorizer(Actor("ASSOCIATION_ADMIN")).EnsureTenantPermission(Tenant, CommunityPermissions.SURVEY_MANAGE);
        new CommunityAccessAuthorizer(Actor("CUSTOM", permission: true)).EnsureTenantPermission(Tenant, CommunityPermissions.SURVEY_MANAGE);
        foreach (var actor in new[] { Actor("ASSOCIATION_ADMIN", Guid.NewGuid()), Actor("CUSTOM"),
            Actor("CUSTOM", permission: true, scope: "UNIT"), Actor("BUSINESS_OWNER", permission: true) })
            Assert.Throws<ForbiddenException>(() => new CommunityAccessAuthorizer(actor).EnsureTenantPermission(Tenant, CommunityPermissions.SURVEY_MANAGE));
    }

    [Fact]
    public async Task EligibilityRequiresVerifiedActiveCompanyContextAndMatchingAudience()
    {
        var boundary = new MembershipStub();
        var access = new SurveyAccess(Actor("BUSINESS_OWNER"), boundary);
        var context = await access.ResolveAsync(Tenant, default);
        Assert.True(SurveyAccess.Matches(Draft(), context));
        Assert.False(SurveyAccess.Matches(Draft(audiences: [new("COMPANY", Guid.NewGuid())]), context));
        Assert.Throws<ForbiddenException>(() => access.EnsureParticipant(Guid.NewGuid()));
        Assert.Throws<ForbiddenException>(() => new SurveyAccess(Actor("ASSOCIATION_ADMIN"), boundary).EnsureParticipant(Tenant));
        boundary.Active = false;
        await Assert.ThrowsAsync<ForbiddenException>(() => access.ResolveAsync(Tenant, default));
        boundary.Unavailable = true;
        await Assert.ThrowsAsync<ExternalDependencyUnavailableException>(() => access.ResolveAsync(Tenant, default));
    }

    [Fact]
    public void UnknownUnitEligibilityFailsClosedWithoutChangingAllMemberAudience()
    {
        var reader = new ContentReaderContext(Tenant, Account, Company, true, true, [], [], OrganizationUnitsVerified: false);
        Assert.True(SurveyAccess.Matches(Draft(), reader));
        Assert.Throws<ExternalDependencyUnavailableException>(() => SurveyAccess.Matches(Draft(audiences: [new("ORGANIZATION_UNIT", Guid.NewGuid())]), reader));
    }

    private sealed class MembershipStub : IContentMembershipBoundary
    {
        public bool Active { get; set; } = true;
        public bool Unavailable { get; set; }
        public Task<bool> ValidateAudienceAsync(Guid tenantId, AudienceTarget target, CancellationToken ct) => throw new NotSupportedException();
        public Task<ContentReaderContext> ResolveReaderAsync(Guid tenantId, Guid accountId, Guid? companyId, CancellationToken ct)
        {
            if (Unavailable) throw new ExternalDependencyUnavailableException();
            return Task.FromResult(new ContentReaderContext(tenantId, accountId, companyId, true, Active, [], []));
        }
    }
}
