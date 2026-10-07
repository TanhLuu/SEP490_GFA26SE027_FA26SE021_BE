using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Voting;
using BizConnect.CommunityEvent.Domain.Voting;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;

public sealed class VotingFlowTests
{
    private static string Route(ContentTestHost h) => $"/api/tenants/{h.Tenant}/voting-sessions";
    private static VotingWriteRequest Request(string visibility = "PUBLISHED_AFTER_CLOSE", string rule = "HIGHEST_VOTES") =>
        new("Election", DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow.AddHours(1), visibility, rule,
            Options: [new("A"), new("B", 1)]);
    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }
    private static Task<VotingDto> Create(ContentTestHost host, HttpClient admin, VotingWriteRequest? request = null) =>
        CreateCore(host, admin, request ?? Request());
    private static async Task<VotingDto> CreateCore(ContentTestHost host, HttpClient admin, VotingWriteRequest request) =>
        await Read<VotingDto>(await admin.PostAsJsonAsync(Route(host), request));
    private static async Task<VotingDto> Open(ContentTestHost h, HttpClient admin, VotingDto session) =>
        await Read<VotingDto>(await admin.PostAsJsonAsync($"{Route(h)}/{session.VotingSessionId}/open", new VotingEligibilityRequest()));
    private static Task<HttpResponseMessage> Cast(ContentTestHost h, HttpClient client, VotingDto session, Guid? option = null) =>
        client.PostAsJsonAsync($"{Route(h)}/{session.VotingSessionId}/votes", new CastVoteRequest(option ?? session.Options[0].VotingOptionId));
    private static Func<Task> Rendezvous(int count)
    {
        var arrived = 0;
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        return async () =>
        {
            if (Interlocked.Increment(ref arrived) == count) ready.TrySetResult();
            await ready.Task.WaitAsync(TimeSpan.FromSeconds(20));
        };
    }

    [Fact]
    public async Task SnapshotSurvivesUpstreamChangesAndMappingFailsClosedWithoutReevaluation()
    {
        await using var h = new ContentTestHost(useVotingFake: true);
        using var admin = await h.InitializeAsync();
        using var participant = h.Client("BUSINESS_OWNER");
        var member = h.Voting.Member;
        var s = await Open(h, admin, await Create(h, admin));
        h.Voting.Eligible = []; h.Voting.EligibilityUnavailable = true;
        var available = await Read<PageResult<VotingSummary>>(await participant.GetAsync(Route(h) + "/available?pageSize=1"));
        Assert.Single(available.Items); Assert.Equal(1, available.TotalCount);
        h.Voting.Member = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Forbidden, (await Cast(h, participant, s)).StatusCode);
        Assert.Empty((await Read<PageResult<VotingSummary>>(await participant.GetAsync(Route(h) + "/available"))).Items);
        h.Voting.Member = member; h.Voting.MappingUnavailable = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Cast(h, participant, s)).StatusCode);
        h.Voting.MappingUnavailable = false; h.Voting.WrongMapping = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Cast(h, participant, s)).StatusCode);
        h.Voting.WrongMapping = false;
        Assert.True((await Read<VoteReceipt>(await Cast(h, participant, s))).Accepted);
        Assert.Equal(1, h.Voting.SnapshotCalls);
        await using var db = h.NewDb();
        Assert.Equal(member, (await db.VoteEligibilities.SingleAsync()).MembershipId);
    }

    [Fact]
    public async Task BallotSchemaAndResponsesPreservePrivacyAndParticipationUniqueConstraints()
    {
        await using var h = new ContentTestHost(useVotingFake: true);
        using var admin = await h.InitializeAsync(); using var participant = h.Client("BUSINESS_OWNER");
        var s = await Open(h, admin, await Create(h, admin));
        var receipt = await Read<JsonElement>(await Cast(h, participant, s));
        Assert.Equal(new[] { "accepted", "votedAt" }, receipt.EnumerateObject().Select(p => p.Name).Order().ToArray());
        var response = await Read<JsonElement>(await participant.GetAsync($"{Route(h)}/{s.VotingSessionId}/participation"));
        Assert.True(response.GetProperty("hasVoted").GetBoolean());
        Assert.DoesNotContain(response.EnumerateObject(), p => p.Name.Contains("selected", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(h.Voting.Member.ToString(), response.GetRawText());
        await using var db = h.NewDb();
        var ballot = db.Model.FindEntityType(typeof(Ballot))!;
        Assert.Equal(new[] { "ballot_id", "submitted_at", "voting_option_id", "voting_session_id" }, ballot.GetProperties().Select(p => p.GetColumnName()).Order().ToArray());
        Assert.Equal(2, ballot.GetForeignKeys().Count()); Assert.DoesNotContain(ballot.GetIndexes(), i => i.IsUnique);
        Assert.All(ballot.GetForeignKeys(), fk => Assert.Contains(fk.PrincipalEntityType.ClrType, new[] { typeof(VotingSession), typeof(VotingOption) }));
        var eligibility = db.Model.FindEntityType(typeof(VoteEligibility))!;
        Assert.Contains(eligibility.GetIndexes(), i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual(new[] { "VotingSessionId", "MembershipId" }));
        var participation = db.Model.FindEntityType(typeof(VoteParticipation))!;
        Assert.Contains(participation.GetIndexes(), i => i.IsUnique && i.Properties.Single().Name == "VoteEligibilityId");
        Assert.Null(participation.FindProperty("VotingOptionId"));
        var eligibilityId = (await db.VoteEligibilities.SingleAsync()).VoteEligibilityId;
        db.VoteParticipations.Add(VoteParticipation.Create(eligibilityId));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();
        db.VoteEligibilities.Add(VoteEligibility.Create(s.VotingSessionId, h.Voting.Member, DateTimeOffset.UtcNow));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

}
