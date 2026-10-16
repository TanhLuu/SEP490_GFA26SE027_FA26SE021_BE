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
    private static SurveyAnswerInput[] Answers(SurveyDto survey, decimal number = 2, decimal rating = 3, bool second = false)
    {
        var q = survey.Questions.ToArray();
        return [new(q[0].QuestionId, "Feedback"), new(q[1].QuestionId, NumberValue: number), new(q[2].QuestionId, NumberValue: rating),
            new(q[3].QuestionId, OptionIds: [q[3].Options[second ? 1 : 0].OptionId]),
            new(q[4].QuestionId, OptionIds: second ? [q[4].Options[0].OptionId] : q[4].Options.Select(o => o.OptionId).ToArray())];
    }

    [Fact]
    public async Task AnonymousResponsesDeduplicatePerCompanyWithoutLinkingAnswers()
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
        Assert.Single(rows);
        Assert.All(rows, row => { Assert.Null(row.AccountId); Assert.Null(row.CompanyId); });
        var results = await admin.GetAsync($"{Route(host)}/{survey.SurveyId}/results");
        Assert.Equal(HttpStatusCode.OK, results.StatusCode);
        var json = await results.Content.ReadAsStringAsync();
        Assert.DoesNotContain(host.Account.ToString(), json);
        Assert.DoesNotContain(host.Company.ToString(), json);
        Assert.DoesNotContain("accountId", json);
        Assert.DoesNotContain("companyId", json);
        Assert.DoesNotContain("responseId", json);
        Assert.Single(await db.OutboxMessages.Where(x => x.EventType == "CommunitySurveyOpened").ToListAsync());
        var participation = Assert.Single(await db.SurveyParticipations.ToListAsync());
        Assert.Equal(host.Company, participation.CompanyId);
        await admin.PostAsync($"{Route(host)}/{survey.SurveyId}/cancel", null);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PostAsJsonAsync($"{Route(host)}/{survey.SurveyId}/responses", new SurveySubmitRequest(Answers(survey)))).StatusCode);
        Assert.Equal(1, await db.SurveyResponses.CountAsync());
    }

}
