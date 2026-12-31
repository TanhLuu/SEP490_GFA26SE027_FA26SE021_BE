using System.Net;
using System.Net.Http.Json;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;
using BizConnect.InsightsAudit.Infrastructure.Messaging;
using BizConnect.InsightsAudit.IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace BizConnect.InsightsAudit.IntegrationTests.Features.MemberEngagement;

/// <summary>"AI phân tích": the request is queued, the real worker runs it, and the page reads the result.</summary>
[Collection(TestCollection.Name)]
[Trait("Flow", "MF06")]
public sealed class CareSuggestionTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private readonly TestClock clock = new();
    private readonly TestNarrative narrative = new();
    private IntegrationWebApplicationFactory factory = null!;
    private TestSources sources = null!;
    private HttpClient client = null!;
    private string Route => $"/api/insights/tenants/{factory.Iam.Tenant}/engagement";

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        factory = new(fixture);
        sources = new(factory.Iam.Tenant, clock);
        client = sources.Host(factory, services =>
        {
            services.RemoveAll<IEngagementNarrative>();
            services.AddSingleton<IEngagementNarrative>(narrative);
            services.AddHostedService<EngagementNarrativeWorker>();
        }).CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", factory.AccessToken());
    }

    public async Task DisposeAsync()
    {
        client.Dispose();
        await factory.DisposeAsync();
    }

    [Fact]
    public async Task Suggestions_AreWrittenFromTheMembersOwnNumbersAndResult()
    {
        var quiet = sources.Add(0, previous: 5);
        sources.Open.Add(new("EVENT", "Gặp mặt đầu xuân", clock.Now.AddDays(4)));
        using (var evaluated = await client.PostAsync(Route + "/evaluations", null))
            Assert.True(evaluated.IsSuccessStatusCode, await evaluated.Content.ReadAsStringAsync());
        var request = Guid.NewGuid();

        var queued = await QueueAsync(quiet, request);
        var again = await QueueAsync(quiet, request);
        var done = await FinishedAsync(queued.JobId);

        Assert.Equal(queued.JobId, again.JobId);
        Assert.Equal(EngagementJobStatus.SUCCEEDED, done.Status);
        Assert.Equal(TestNarrative.Suggestion, Assert.Single(done.Result!.Assessment!.SuggestedActions));
        var facts = Assert.Single(narrative.Asked);
        Assert.Equal(quiet, facts.CompanyId);
        Assert.Equal(nameof(EngagementClassification.NEEDS_ATTENTION), facts.ModelClassification!.Result);
        Assert.Equal(0, facts.Activities.Single(activity => activity.Code == "EVENTS_ATTENDED").Count);
        // The term ends in ten days, then the events the member stopped attending, with one to invite them to.
        Assert.Equal(["MEMBERSHIP_ENDING", "EVENTS"], facts.Care!.Focus.Select(focus => focus.Topic));
        Assert.Equal("tháng trước dự 5 sự kiện nhưng 30 ngày qua không dự sự kiện nào", facts.Care.Focus[1].Situation);
        Assert.Equal("Gặp mặt đầu xuân", facts.Care.Focus[1].Occasion);
    }

    [Fact]
    public async Task AModelThatDoesNotAnswer_LeavesAReasonAndNoSuggestion()
    {
        var member = sources.Add(5);
        narrative.Failure = "AI_PROVIDER_TIMEOUT";

        var done = await FinishedAsync((await QueueAsync(member, Guid.NewGuid())).JobId);

        Assert.Equal((EngagementJobStatus.FAILED, "AI_PROVIDER_TIMEOUT"), (done.Status, done.ErrorCode));
        Assert.Null(done.Result);
    }

    private async Task<EngagementNarrativeJobView> QueueAsync(Guid company, Guid request)
    {
        using var response = await client.PostAsJsonAsync($"{Route}/{company}/ai-analysis", new { clientRequestId = request });
        Assert.True(response.StatusCode is HttpStatusCode.Accepted or HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<EngagementNarrativeJobView>(MemberAssessmentContract.Json))!;
    }

    private async Task<EngagementNarrativeJobView> FinishedAsync(Guid job)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            var view = (await client.GetFromJsonAsync<EngagementNarrativeJobView>($"{Route}/ai-analysis/jobs/{job}", MemberAssessmentContract.Json))!;
            if (view.Status is EngagementJobStatus.SUCCEEDED or EngagementJobStatus.FAILED) return view;
            await Task.Delay(100);
        }
        throw new TimeoutException("The worker did not finish the analysis.");
    }

    private sealed class TestNarrative : IEngagementNarrative
    {
        public const string Suggestion = "Gọi điện hỏi thăm và mời hội viên tham gia sự kiện gần nhất.";
        public string? Failure { get; set; }
        public List<MemberAssessmentFacts> Asked { get; } = [];

        public Task<EngagementNarrativePreparation> PrepareAsync(Guid tenant, Guid company, Guid requestId, CancellationToken ct) =>
            throw new InvalidOperationException("The request already carries the member's facts.");

        public Task<EngagementNarrativeView> AnalyzePreparedAsync(Guid tenant, Guid company, Guid requestId, EngagementNarrativePreparation preparation, CancellationToken ct)
        {
            if (Failure is { } code) throw new InsightsFailure(InsightsFailureKind.Unavailable, code);
            var facts = MemberAssessmentContract.Facts(preparation);
            Asked.Add(facts);
            var assessment = new MemberAssessment(["Hội viên chưa tham gia sự kiện nào trong kỳ này."], [Suggestion]);
            return Task.FromResult(new EngagementNarrativeView(Guid.NewGuid(), preparation.ExpectedLevel, Suggestion, false, Assessment: assessment, Facts: facts));
        }
    }
}
