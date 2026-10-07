using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Surveys;
using BizConnect.CommunityEvent.Domain.Surveys;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;

public sealed class SurveyFlowTests
{
    private static string Route(ContentTestHost host) => $"/api/tenants/{host.Tenant}/surveys";
    private static SurveyWriteRequest Write(bool anonymous = false, SurveyAudienceInput[]? audiences = null) =>
        new("Member feedback", AnonymousResponse: anonymous, Audiences: audiences ?? [new("ALL_MEMBERS")],
            Questions: [new("Text", "TEXT", true, 0), new("Number", "NUMBER", true, 1), new("Rating", "RATING", true, 2),
                new("Single", "SINGLE_CHOICE", true, 3, [new("A", 0), new("B", 1)]),
                new("Multiple", "MULTIPLE_CHOICE", true, 4, [new("A", 0), new("B", 1)]), new("Optional", "TEXT", false, 5)]);
    private static async Task<T> Read<T>(HttpResponseMessage response, HttpStatusCode status = HttpStatusCode.OK)
    {
        var json = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == status, $"Expected {status}, got {response.StatusCode}: {json}");
        return JsonSerializer.Deserialize<T>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
    }
    private static Task<SurveyDto> Create(HttpClient client, ContentTestHost host, SurveyWriteRequest? request = null) =>
        SendCreate(client, Route(host), request ?? Write());
    private static async Task<SurveyDto> SendCreate(HttpClient client, string route, SurveyWriteRequest request) =>
        await Read<SurveyDto>(await client.PostAsJsonAsync(route, request), HttpStatusCode.Created);
    private static async Task<SurveyDto> Open(HttpClient client, ContentTestHost host, SurveyDto draft) =>
        await Read<SurveyDto>(await client.PostAsync($"{Route(host)}/{draft.SurveyId}/open", null));
    private static SurveyAnswerInput[] Answers(SurveyDto survey, decimal number = 2, decimal rating = 0, bool second = false)
    {
        var q = survey.Questions.ToArray();
        return [new(q[0].QuestionId, "Feedback"), new(q[1].QuestionId, NumberValue: number), new(q[2].QuestionId, NumberValue: rating),
            new(q[3].QuestionId, OptionIds: [q[3].Options[second ? 1 : 0].OptionId]),
            new(q[4].QuestionId, OptionIds: second ? [q[4].Options[0].OptionId] : q[4].Options.Select(o => o.OptionId).ToArray())];
    }

    [Fact]
    public async Task CreateDraftUsesTrustedCreatorTenantAndManagementScope()
    {
        await using var host = new ContentTestHost();
        using var admin = await host.InitializeAsync();
        var draft = await Read<SurveyDto>(await admin.PostAsJsonAsync(Route(host), new
        {
            title = "Draft",
            createdByAccountId = Guid.NewGuid(),
            tenantId = Guid.NewGuid(),
            surveyId = Guid.NewGuid(),
            status = "OPEN",
            createdAt = DateTimeOffset.MinValue
        }), HttpStatusCode.Created);
        Assert.Equal("DRAFT", draft.Status);
        Assert.Equal(host.Account, draft.CreatedByAccountId);
        Assert.Equal(host.Tenant, draft.TenantId);
        using var foreign = host.Client(tenant: Guid.NewGuid());
        Assert.Equal(HttpStatusCode.Forbidden, (await foreign.GetAsync($"{Route(host)}/{draft.SurveyId}")).StatusCode);
        var otherTenant = Guid.NewGuid();
        using var other = host.Client(tenant: otherTenant);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/tenants/{otherTenant}/surveys/{draft.SurveyId}")).StatusCode);
        foreach (var actor in new[] { host.Client("BUSINESS_OWNER"), host.Client("CUSTOM"),
            host.Client("CUSTOM", scope: "UNIT", unit: Guid.NewGuid(), surveyPermissions: true) })
        {
            using (actor) Assert.Equal(HttpStatusCode.Forbidden, (await actor.PostAsJsonAsync(Route(host), Write())).StatusCode);
        }
        using var staff = host.Client("CUSTOM", scope: "TENANT", surveyPermissions: true);
        await Create(staff, host);
        host.Sql.Commands.Clear();
        var page = await Read<PageResult<SurveySummary>>(await admin.GetAsync(Route(host) + "?pageSize=1"));
        Assert.Equal(2, page.TotalCount);
        Assert.Single(page.Items);
        Assert.Contains(host.Sql.Commands, sql => sql.Contains("LIMIT") && sql.Contains("OFFSET"));
    }

    [Fact]
    public async Task OpenCloseAndCancelPreserveLifecycleAndRelationalQuestionnaire()
    {
        await using var host = new ContentTestHost();
        using var admin = await host.InitializeAsync();
        var survey = await Open(admin, host, await Create(admin, host));
        Assert.Equal("OPEN", survey.Status);
        Assert.NotNull(survey.OpensAt);
        await using var db = host.NewDb();
        Assert.Equal(6, await db.SurveyQuestions.CountAsync());
        Assert.Equal(4, await db.SurveyOptions.CountAsync());
        Assert.Single(await db.SurveyAudiences.ToListAsync());
        Assert.Empty(await db.OutboxMessages.ToListAsync());
        var closed = await Read<SurveyDto>(await admin.PostAsync($"{Route(host)}/{survey.SurveyId}/close", null));
        Assert.Equal("CLOSED", closed.Status);
        Assert.NotNull(closed.ClosesAt);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"{Route(host)}/{survey.SurveyId}/open", null)).StatusCode);
        var cancelled = await Create(admin, host);
        await Read<SurveyDto>(await admin.PostAsync($"{Route(host)}/{cancelled.SurveyId}/cancel", null));
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"{Route(host)}/{cancelled.SurveyId}/open", null)).StatusCode);
        host.Membership.Active = true;
        using var owner = host.Client("BUSINESS_OWNER");
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"{Route(host)}/{cancelled.SurveyId}/participation")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"{Route(host)}/{closed.SurveyId}/participation")).StatusCode);
    }

    [Fact]
    public async Task InvalidOpenLeavesDraftWithoutPartialMutation()
    {
        await using var host = new ContentTestHost();
        using var admin = await host.InitializeAsync();
        foreach (var request in new[] { Write() with { Audiences = [] }, Write() with { Questions = [] },
            Write() with { Questions = [new("Choice", "SINGLE_CHOICE", true, Options: [new("Only one")])] } })
        {
            var draft = await Create(admin, host, request);
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync($"{Route(host)}/{draft.SurveyId}/open", null)).StatusCode);
            Assert.Equal("DRAFT", (await Read<SurveyDto>(await admin.GetAsync($"{Route(host)}/{draft.SurveyId}"))).Status);
        }
    }

    [Fact]
    public async Task DraftReplacementIsAtomicAndOpenQuestionnaireIsFrozen()
    {
        await using var host = new ContentTestHost();
        using var admin = await host.InitializeAsync();
        var draft = await Create(admin, host);
        var oldIds = draft.Questions.Select(q => q.QuestionId).ToArray();
        draft = await Read<SurveyDto>(await admin.PutAsJsonAsync($"{Route(host)}/{draft.SurveyId}", Write() with { Title = "Updated" }));
        await using (var db = host.NewDb())
            Assert.False(await db.SurveyQuestions.AnyAsync(q => oldIds.Contains(q.QuestionId)));
        var open = await Open(admin, host, draft);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsJsonAsync($"{Route(host)}/{open.SurveyId}",
            Write(true) with { Audiences = [], Questions = [] })).StatusCode);
        var stored = await Read<SurveyDto>(await admin.GetAsync($"{Route(host)}/{open.SurveyId}"));
        Assert.False(stored.AnonymousResponse);
        Assert.Equal(open.Questions.Select(q => q.QuestionId), stored.Questions.Select(q => q.QuestionId));
        await admin.PostAsync($"{Route(host)}/{open.SurveyId}/cancel", null);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsJsonAsync($"{Route(host)}/{open.SurveyId}", Write())).StatusCode);
    }

    [Fact]
    public async Task ParticipantEligibilityUsesAllFourAudiencesAndFailsClosed()
    {
        foreach (var type in new[] { "ALL_MEMBERS", "MEMBERSHIP_TIER", "ORGANIZATION_UNIT", "COMPANY" })
        {
            await using var host = new ContentTestHost();
            using var admin = await host.InitializeAsync();
            var target = type == "COMPANY" ? host.Company : Guid.NewGuid();
            var survey = await Open(admin, host, await Create(admin, host, Write(audiences: [new(type, type == "ALL_MEMBERS" ? null : target)])));
            host.Membership.Active = type != "ALL_MEMBERS";
            host.Membership.CompanyUsable = type != "COMPANY";
            using var owner = host.Client("BUSINESS_OWNER");
            var participation = $"{Route(host)}/{survey.SurveyId}/participation";
            Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync(participation)).StatusCode);
            host.Membership.Active = host.Membership.CompanyUsable = true;
            host.Membership.TierIds = [target];
            host.Membership.UnitIds = [target];
            Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync(participation)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(participation)).StatusCode);
            host.Sql.Commands.Clear();
            Assert.Single((await Read<PageResult<SurveySummary>>(await owner.GetAsync(Route(host) + "/available?pageSize=1"))).Items);
            Assert.Contains(host.Sql.Commands, sql => sql.Contains("LIMIT") && sql.Contains("EXISTS") && sql.Contains("OPEN"));
            using var wrongTenant = host.Client("BUSINESS_OWNER", tenant: Guid.NewGuid());
            // BO authority is COMPANY-scoped, not a mutable JWT tenant claim. The membership boundary supplies eligibility.
            Assert.Equal(HttpStatusCode.OK, (await wrongTenant.GetAsync(participation)).StatusCode);
            host.Membership.Unavailable = true;
            Assert.Equal(HttpStatusCode.ServiceUnavailable, (await owner.GetAsync(participation)).StatusCode);
        }
        await using var unconfigured = new ContentTestHost(useMembershipFake: false);
        using var unconfiguredAdmin = await unconfigured.InitializeAsync();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await unconfiguredAdmin.PostAsJsonAsync(Route(unconfigured),
            Write(audiences: [new("COMPANY", unconfigured.Company)]))).StatusCode);
        var all = await Open(unconfiguredAdmin, unconfigured, await Create(unconfiguredAdmin, unconfigured));
        using var unconfiguredOwner = unconfigured.Client("BUSINESS_OWNER");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await unconfiguredOwner.GetAsync($"{Route(unconfigured)}/{all.SurveyId}/participation")).StatusCode);
    }

    [Fact]
    public async Task MixedResponsePersistsAtomicallyWithTrustedIdentityAndSelections()
    {
        await using var host = new ContentTestHost();
        using var admin = await host.InitializeAsync();
        var survey = await Open(admin, host, await Create(admin, host));
        host.Membership.Active = true;
        using var owner = host.Client("BUSINESS_OWNER");
        var receipt = await Read<SurveySubmissionReceipt>(await owner.PostAsJsonAsync($"{Route(host)}/{survey.SurveyId}/responses",
            new { answers = Answers(survey), accountId = Guid.NewGuid(), companyId = Guid.NewGuid(), responseId = Guid.NewGuid() }));
        await using var db = host.NewDb();
        var response = await db.SurveyResponses.Include(r => r.Answers).ThenInclude(a => a.Options).SingleAsync();
        Assert.Equal(receipt.ResponseId, response.ResponseId);
        Assert.Equal(host.Account, response.AccountId);
        Assert.Equal(host.Company, response.CompanyId);
        Assert.Equal(5, response.Answers.Count);
        Assert.Equal(3, response.Answers.Sum(a => a.Options.Count));
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync($"{Route(host)}/{survey.SurveyId}/results")).StatusCode);
    }

    [Fact]
    public async Task InvalidAnswersAndSqlFailureRollBackEveryResponseRow()
    {
        await using var host = new ContentTestHost();
        using var admin = await host.InitializeAsync();
        var survey = await Open(admin, host, await Create(admin, host));
        host.Membership.Active = true;
        using var owner = host.Client("BUSINESS_OWNER");
        var valid = Answers(survey);
        foreach (var invalid in new[]
        {
            valid.Skip(1).ToArray(),
            valid.Select((a, i) => i == 0 ? a with { QuestionId = Guid.NewGuid() } : a).ToArray(),
            valid.Select((a, i) => i == 3 ? a with { OptionIds = [survey.Questions[4].Options[0].OptionId] } : a).ToArray()
        })
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync($"{Route(host)}/{survey.SurveyId}/responses", new SurveySubmitRequest(invalid))).StatusCode);
        host.Sql.FailAfterInsertTable = "survey_answer_options";
        var failed = await owner.PostAsJsonAsync($"{Route(host)}/{survey.SurveyId}/responses", new SurveySubmitRequest(valid));
        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        Assert.DoesNotContain("Injected", await failed.Content.ReadAsStringAsync());
        await using var db = host.NewDb();
        Assert.Empty(await db.SurveyResponses.ToListAsync());
        Assert.Empty(await db.SurveyAnswers.ToListAsync());
        Assert.Empty(await db.SurveyAnswerOptions.ToListAsync());
    }

    [Fact]
    public async Task AnonymousResponsesAndResultsKeepNoIdentityAndDoNotPromiseDeduplication()
    {
        await using var host = new ContentTestHost();
        using var admin = await host.InitializeAsync();
        var survey = await Open(admin, host, await Create(admin, host, Write(true)));
        host.Membership.Active = true;
        using var owner = host.Client("BUSINESS_OWNER");
        for (var i = 0; i < 2; i++)
            await Read<SurveySubmissionReceipt>(await owner.PostAsJsonAsync($"{Route(host)}/{survey.SurveyId}/responses", new SurveySubmitRequest(Answers(survey))));
        await using var db = host.NewDb();
        var rows = await db.SurveyResponses.ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, row => { Assert.Null(row.AccountId); Assert.Null(row.CompanyId); });
        var results = await admin.GetAsync($"{Route(host)}/{survey.SurveyId}/results");
        Assert.Equal(HttpStatusCode.OK, results.StatusCode);
        var json = await results.Content.ReadAsStringAsync();
        Assert.DoesNotContain(host.Account.ToString(), json);
        Assert.DoesNotContain(host.Company.ToString(), json);
        Assert.DoesNotContain("accountId", json);
        Assert.DoesNotContain("companyId", json);
        Assert.DoesNotContain("responseId", json);
        Assert.Empty(await db.OutboxMessages.ToListAsync());
        await admin.PostAsync($"{Route(host)}/{survey.SurveyId}/cancel", null);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PostAsJsonAsync($"{Route(host)}/{survey.SurveyId}/responses", new SurveySubmitRequest(Answers(survey)))).StatusCode);
        Assert.Equal(2, await db.SurveyResponses.CountAsync());
    }

    [Fact]
    public async Task ResultsAggregateChoicesPercentagesAndNumericRatingAverages()
    {
        await using var host = new ContentTestHost();
        using var admin = await host.InitializeAsync();
        var survey = await Open(admin, host, await Create(admin, host));
        host.Membership.Active = true;
        using var owner = host.Client("BUSINESS_OWNER");
        foreach (var answers in new[] { Answers(survey), Answers(survey, 4, 10, true) })
            await Read<SurveySubmissionReceipt>(await owner.PostAsJsonAsync($"{Route(host)}/{survey.SurveyId}/responses", new SurveySubmitRequest(answers)));
        var result = await Read<SurveyResults>(await admin.GetAsync($"{Route(host)}/{survey.SurveyId}/results"));
        Assert.Equal(2, result.TotalResponses);
        Assert.Equal(2, result.Questions[0].AnsweredCount);
        Assert.Equal(3d, result.Questions[1].Average);
        Assert.Equal(5d, result.Questions[2].Average);
        Assert.Equal(2, result.Questions[2].NumericCount);
        Assert.All(result.Questions[3].Options, o => { Assert.Equal(1, o.Count); Assert.Equal(50m, o.Percentage); });
        Assert.Equal(100m, result.Questions[4].Options[0].Percentage);
        Assert.Equal(50m, result.Questions[4].Options[1].Percentage);
        Assert.Equal(0, result.Questions[5].AnsweredCount);
    }

    [Fact]
    public async Task SchemaMigrationKeysForeignKeysAndOpenApiMatchCanonicalInventory()
    {
        using var db = new CommunityEventDbContext(new DbContextOptionsBuilder<CommunityEventDbContext>().UseNpgsql().Options);
        var entities = db.Model.GetEntityTypes().Where(e => e.ClrType.Namespace != "BizConnect.CommunityEvent.Domain.CheckIn").Where(e => e.ClrType.Namespace is not ("BizConnect.CommunityEvent.Domain.Voting" or "BizConnect.CommunityEvent.Domain.Events")).ToArray();
        Assert.Equal(13, entities.Length);
        var surveyEntities = entities.Where(e => e.ClrType.Namespace == typeof(Survey).Namespace).ToArray();
        Assert.Equal(7, surveyEntities.Length);
        Assert.Equal(11, entities.Sum(e => e.GetForeignKeys().Count()));
        Assert.Equal(8, surveyEntities.Sum(e => e.GetForeignKeys().Count()));
        Assert.All(entities.SelectMany(e => e.GetForeignKeys()), fk => Assert.Contains(fk.PrincipalEntityType, entities));
        foreach (var entity in surveyEntities)
            foreach (var forbidden in new[] { "Version", "UpdatedAt", "MembershipId", "EligibilityId", "AnonymousTokenId", "OrganizationUnitId" })
                Assert.Null(entity.FindProperty(forbidden));
        var answer = db.Model.FindEntityType(typeof(SurveyAnswer))!;
        Assert.Contains(answer.GetIndexes(), i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual(new[] { "ResponseId", "QuestionId" }));
        Assert.Equal("numeric(20,4)", answer.FindProperty("NumberValue")!.GetColumnType());
        Assert.Equal(new[] { "AnswerId", "OptionId" }, db.Model.FindEntityType(typeof(SurveyAnswerOption))!.FindPrimaryKey()!.Properties.Select(p => p.Name));
        Assert.DoesNotContain(db.Model.FindEntityType(typeof(SurveyAudience))!.GetIndexes(), i => i.IsUnique);
        Assert.DoesNotContain(db.Model.FindEntityType(typeof(SurveyResponse))!.GetIndexes(), i => i.IsUnique);
        var assembly = db.GetService<IMigrationsAssembly>();
        Assert.Equal(3, assembly.Migrations.Count(x => !x.Key.EndsWith("_AddCommunityVoting") && !x.Key.EndsWith("_AddCommunityEvents") && !x.Key.EndsWith("_AddCommunityEventCheckIn")));
        var migration = assembly.CreateMigration(assembly.Migrations.Single(m => m.Key.EndsWith("_AddCommunitySurveys")).Value, db.Database.ProviderName!);
        var tables = migration.UpOperations.OfType<CreateTableOperation>().ToArray();
        Assert.Equal(new[] { "survey_answer_options", "survey_answers", "survey_audiences", "survey_options", "survey_questions", "survey_responses", "surveys" },
            tables.Select(t => t.Name).Order().ToArray());
        Assert.Equal(8, tables.Sum(t => t.ForeignKeys.Count));
        Assert.All(migration.UpOperations, op => Assert.True(op is CreateTableOperation or CreateIndexOperation));
        Assert.False(db.Database.HasPendingModelChanges());
        await using var host = new ContentTestHost();
        using var admin = await host.InitializeAsync();
        var swagger = await Read<JsonElement>(await admin.GetAsync("/swagger/v1/swagger.json"));
        var paths = swagger.GetProperty("paths");
        foreach (var suffix in new[] { "", "/{surveyId}", "/{surveyId}/open", "/{surveyId}/close", "/{surveyId}/cancel",
            "/{surveyId}/results", "/available", "/{surveyId}/participation", "/{surveyId}/responses" })
            Assert.True(paths.TryGetProperty("/api/tenants/{tenantId}/surveys" + suffix, out _));
    }
}
