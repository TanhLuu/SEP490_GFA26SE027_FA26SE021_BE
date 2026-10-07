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
    public async Task CreateUsesActorAndAllOperationsRequireFeatureAndTenantPermission()
    {
        await using var h = new ContentTestHost(useVotingFake: true);
        using var admin = await h.InitializeAsync();
        var body = JsonSerializer.SerializeToNode(Request(), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        body["createdByAccountId"] = Guid.NewGuid(); body["status"] = "OPEN"; body["tenantId"] = Guid.NewGuid();
        var created = await Read<VotingDto>(await admin.PostAsJsonAsync(Route(h), body));
        Assert.Equal("DRAFT", created.Status); Assert.Equal(h.Account, created.CreatedByAccountId); Assert.Equal(h.Tenant, created.TenantId);
        using var custom = h.Client("CUSTOM", scope: "TENANT", votingPermissions: true);
        Assert.Equal(HttpStatusCode.OK, (await custom.GetAsync($"{Route(h)}/{created.VotingSessionId}")).StatusCode);
        foreach (var client in new[] { h.Client("BUSINESS_OWNER"), h.Client("SUPER_ADMIN"), h.Client(tenant: Guid.NewGuid()),
            h.Client("CUSTOM", scope: "UNIT", unit: Guid.NewGuid(), votingPermissions: true), h.Client("CUSTOM", scope: "TENANT") })
        {
            using (client) Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(Route(h), Request())).StatusCode);
        }
        using var anonymous = h.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Route(h))).StatusCode);
        h.Voting.Enabled = false;
        using var participant = h.Client("BUSINESS_OWNER");
        foreach (var path in new[] { Route(h), $"{Route(h)}/{created.VotingSessionId}/results" })
            Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await participant.GetAsync(Route(h) + "/available")).StatusCode);
        h.Voting.FeatureUnavailable = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await admin.GetAsync(Route(h))).StatusCode);
        await using var production = new ContentTestHost();
        using var prodAdmin = await production.InitializeAsync();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await prodAdmin.PostAsJsonAsync(Route(production), Request())).StatusCode);
    }

    [Fact]
    public async Task ConcurrentOpenPersistsOneDeduplicatedSnapshotAndFreezesConfiguration()
    {
        await using var h = new ContentTestHost(useVotingFake: true);
        using var admin = await h.InitializeAsync();
        var s = await Create(h, admin);
        h.Voting.Eligible = [h.Voting.Member, h.Voting.Member, Guid.NewGuid()];
        h.Voting.BeforeSnapshot = Rendezvous(2);
        var criteria = new VotingEligibilityRequest([Guid.NewGuid()], [Guid.NewGuid()]);
        var path = $"{Route(h)}/{s.VotingSessionId}";
        var replies = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => admin.PostAsJsonAsync(path + "/open", criteria)));
        Assert.Single(replies, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(replies, r => r.StatusCode == HttpStatusCode.Conflict);
        var opened = await Read<VotingDto>(replies.Single(r => r.IsSuccessStatusCode));
        Assert.Equal("OPEN", opened.Status); Assert.NotNull(opened.EligibilitySnapshottedAt);
        Assert.Equal(criteria.MembershipTierIds, h.Voting.LastCriteria!.MembershipTierIds);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsJsonAsync(path, Request())).StatusCode);
        await using var db = h.NewDb();
        Assert.Equal(2, await db.VoteEligibilities.CountAsync()); Assert.Equal(2, await db.VoteParticipations.CountAsync());
        Assert.All(await db.VoteParticipations.ToListAsync(), p => { Assert.False(p.HasVoted); Assert.Null(p.VotedAt); });
        Assert.Equal(opened.EligibilitySnapshottedAt, (await db.VotingSessions.SingleAsync()).EligibilitySnapshottedAt);
    }

    [Fact]
    public async Task OpenDependencyOrPersistenceFailureRollsBackAndConcurrentDraftEditIsRejected()
    {
        await using var h = new ContentTestHost(useVotingFake: true);
        using var admin = await h.InitializeAsync();
        var s = await Create(h, admin); var path = $"{Route(h)}/{s.VotingSessionId}";
        h.Voting.EligibilityUnavailable = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await admin.PostAsJsonAsync(path + "/open", new VotingEligibilityRequest())).StatusCode);
        h.Voting.EligibilityUnavailable = false;
        h.Sql.FailAfterInsertTable = "vote_participations";
        Assert.Equal(HttpStatusCode.InternalServerError, (await admin.PostAsJsonAsync(path + "/open", new VotingEligibilityRequest())).StatusCode);
        h.Sql.FailAfterInsertTable = null;
        await using (var db = h.NewDb())
        {
            var draft = await db.VotingSessions.SingleAsync();
            Assert.Equal("DRAFT", draft.Status); Assert.Null(draft.EligibilitySnapshottedAt);
            Assert.Empty(await db.VoteEligibilities.ToListAsync()); Assert.Empty(await db.VoteParticipations.ToListAsync());
        }
        h.Voting.BeforeSnapshot = async () =>
            Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(path, Request() with { Title = "Changed during resolution" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync(path + "/open", new VotingEligibilityRequest())).StatusCode);
        h.Voting.BeforeSnapshot = null;
        h.Voting.Eligible = [Guid.Empty];
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await admin.PostAsJsonAsync(path + "/open", new VotingEligibilityRequest())).StatusCode);
        await using var verify = h.NewDb();
        Assert.Equal("DRAFT", (await verify.VotingSessions.SingleAsync()).Status);
        Assert.Empty(await verify.VoteEligibilities.ToListAsync());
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
    public async Task CastAtomicallyUpdatesParticipationAndInsertsBallotOrRollsBackBoth()
    {
        await using var h = new ContentTestHost(useVotingFake: true);
        using var admin = await h.InitializeAsync(); using var participant = h.Client("BUSINESS_OWNER");
        var s = await Open(h, admin, await Create(h, admin));
        var other = await Create(h, admin);
        Assert.Equal(HttpStatusCode.BadRequest, (await Cast(h, participant, s, other.Options[0].VotingOptionId)).StatusCode);
        h.Sql.FailAfterInsertTable = "ballots";
        var failed = await Cast(h, participant, s);
        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        Assert.DoesNotContain("INSERT", await failed.Content.ReadAsStringAsync());
        h.Sql.FailAfterInsertTable = null;
        await using (var db = h.NewDb())
        {
            Assert.Empty(await db.Ballots.ToListAsync());
            var p = await db.VoteParticipations.SingleAsync(); Assert.False(p.HasVoted); Assert.Null(p.VotedAt);
        }
        var receipt = await Read<VoteReceipt>(await Cast(h, participant, s)); Assert.True(receipt.Accepted);
        await using var verify = h.NewDb();
        var participation = await verify.VoteParticipations.SingleAsync();
        Assert.True(participation.HasVoted); Assert.Equal(receipt.VotedAt, participation.VotedAt);
        Assert.Single(await verify.Ballots.ToListAsync()); Assert.Empty(await verify.OutboxMessages.ToListAsync());
        Assert.Contains(h.Sql.Commands, sql => sql.StartsWith("UPDATE \"vote_participations\"") && sql.Contains("WHERE") && sql.Contains("NOT"));
    }

    [Fact]
    public async Task ConcurrentRequestsFromSameMembershipProduceExactlyOneBallot()
    {
        await using var h = new ContentTestHost(useVotingFake: true);
        using var admin = await h.InitializeAsync();
        using var firstActor = h.Client("BUSINESS_OWNER"); using var secondActor = h.Client("BUSINESS_OWNER", account: Guid.NewGuid());
        var s = await Open(h, admin, await Create(h, admin));
        h.Voting.BeforeMapping = Rendezvous(2);
        var replies = await Task.WhenAll(Cast(h, firstActor, s), Cast(h, secondActor, s, s.Options[1].VotingOptionId));
        Assert.Single(replies, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(replies, r => r.StatusCode == HttpStatusCode.Conflict);
        h.Voting.BeforeMapping = null;
        Assert.Equal(HttpStatusCode.Conflict, (await Cast(h, firstActor, s)).StatusCode);
        await using var db = h.NewDb();
        Assert.Single(await db.Ballots.ToListAsync());
        var participation = await db.VoteParticipations.SingleAsync(); Assert.True(participation.HasVoted); Assert.NotNull(participation.VotedAt);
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

    [Fact]
    public async Task CloseAggregatesBallotsInSqlWithTurnoutAndDecision()
    {
        await using var h = new ContentTestHost(useVotingFake: true);
        using var admin = await h.InitializeAsync(); using var participant = h.Client("BUSINESS_OWNER");
        var members = Enumerable.Range(0, 4).Select(_ => Guid.NewGuid()).ToArray(); h.Voting.Eligible = members;
        var s = await Open(h, admin, await Create(h, admin, Request(rule: "SIMPLE_MAJORITY")));
        for (var i = 0; i < 3; i++)
        {
            h.Voting.Member = members[i];
            await Read<VoteReceipt>(await Cast(h, participant, s, s.Options[i == 2 ? 1 : 0].VotingOptionId));
        }
        var path = $"{Route(h)}/{s.VotingSessionId}";
        var closed = await Read<VotingDto>(await admin.PostAsync(path + "/close", null));
        Assert.NotNull(closed.ClosedAt); Assert.Equal(s.ClosesAt, closed.ClosesAt);
        var results = await Read<VotingResults>(await admin.GetAsync(path + "/results"));
        Assert.Equal(4, results.TotalEligible); Assert.Equal(3, results.TotalVotesCast); Assert.Equal(75, results.TurnoutPercentage);
        Assert.Equal(new long[] { 2, 1 }, results.Options.Select(o => o.Count));
        Assert.Equal(new[] { s.Options[0].VotingOptionId }, results.Decision!.QualifyingOptionIds);
        Assert.Contains(h.Sql.Commands, sql => sql.Contains("GROUP BY") && sql.Contains("ballots"));
        h.Voting.Member = members[3];
        Assert.Equal(HttpStatusCode.Conflict, (await Cast(h, participant, s)).StatusCode);
    }

    [Fact]
    public async Task VisibilityRequiresExplicitPublicationAndCancelPreservesHistory()
    {
        await using var h = new ContentTestHost(useVotingFake: true);
        using var admin = await h.InitializeAsync(); using var participant = h.Client("BUSINESS_OWNER");
        foreach (var visibility in new[] { "INTERNAL_ONLY", "PUBLISHED_AFTER_CLOSE" })
        {
            var s = await Open(h, admin, await Create(h, admin, Request(visibility)));
            var path = $"{Route(h)}/{s.VotingSessionId}";
            await Read<VoteReceipt>(await Cast(h, participant, s));
            Assert.Equal(HttpStatusCode.Forbidden, (await participant.GetAsync(path + "/results")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await participant.GetAsync(path + "/published-results")).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync(path + "/publish-results", null)).StatusCode);
            await Read<VotingDto>(await admin.PostAsync(path + "/close", null));
            Assert.Equal(HttpStatusCode.NotFound, (await participant.GetAsync(path + "/published-results")).StatusCode);
            var publish = await admin.PostAsync(path + "/publish-results", null);
            if (visibility == "INTERNAL_ONLY")
            {
                Assert.Equal(HttpStatusCode.Conflict, publish.StatusCode);
                Assert.Null((await Read<VotingDto>(await admin.GetAsync(path))).PublishedAt);
            }
            else
            {
                Assert.NotNull((await Read<VotingDto>(publish)).PublishedAt);
                var result = await Read<VotingResults>(await participant.GetAsync(path + "/published-results"));
                Assert.Equal(1, result.TotalVotesCast);
                Assert.DoesNotContain(h.Voting.Member.ToString(), JsonSerializer.Serialize(result));
                Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync(path + "/publish-results", null)).StatusCode);
            }
        }
        var cancelled = await Open(h, admin, await Create(h, admin));
        await Read<VoteReceipt>(await Cast(h, participant, cancelled));
        var cancelPath = $"{Route(h)}/{cancelled.VotingSessionId}";
        await Read<VotingDto>(await admin.PostAsync(cancelPath + "/cancel", null));
        Assert.Equal(HttpStatusCode.Conflict, (await Cast(h, participant, cancelled)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync(cancelPath + "/publish-results", null)).StatusCode);
        await using var db = h.NewDb();
        Assert.Equal(3, await db.Ballots.CountAsync()); Assert.Equal(3, await db.VoteEligibilities.CountAsync()); Assert.Equal(3, await db.VoteParticipations.CountAsync());
    }

    [Fact]
    public async Task SchemaMigrationAndOpenApiHaveExactlyFiveNewTablesAndFiveInternalForeignKeys()
    {
        using var db = new CommunityEventDbContext(new DbContextOptionsBuilder<CommunityEventDbContext>().UseNpgsql().Options);
        var entities = db.Model.GetEntityTypes().Where(e => e.ClrType.Namespace != "BizConnect.CommunityEvent.Domain.CheckIn").Where(e => e.ClrType.Namespace != "BizConnect.CommunityEvent.Domain.Events").ToArray(); Assert.Equal(18, entities.Length);
        Assert.Equal(16, entities.Sum(e => e.GetForeignKeys().Count()));
        var voting = entities.Where(e => e.ClrType.Namespace == typeof(Ballot).Namespace).ToArray();
        Assert.Equal(5, voting.Length); Assert.Equal(5, voting.Sum(e => e.GetForeignKeys().Count()));
        Assert.All(entities.SelectMany(e => e.GetForeignKeys()), fk => Assert.Contains(fk.PrincipalEntityType, entities));
        Assert.All(voting, e => Assert.Null(e.GetSchema()));
        var session = db.Model.FindEntityType(typeof(VotingSession))!;
        Assert.Equal(15, session.GetProperties().Count());
        foreach (var name in new[] { "UpdatedAt", "Version", "OrganizationUnitId", "MembershipTierId", "EligibilityJson", "ResultJson" })
            Assert.Null(session.FindProperty(name));
        Assert.Equal("numeric(5,2)", session.FindProperty("ThresholdPercent")!.GetColumnType());
        var assembly = db.GetService<IMigrationsAssembly>(); Assert.Equal(4, assembly.Migrations.Count(m => !m.Key.EndsWith("_AddCommunityEvents") && !m.Key.EndsWith("_AddCommunityEventCheckIn")));
        var migration = assembly.CreateMigration(assembly.Migrations.Single(m => m.Key.EndsWith("_AddCommunityVoting")).Value, db.Database.ProviderName!);
        var tables = migration.UpOperations.OfType<CreateTableOperation>().ToArray();
        Assert.Equal(new[] { "ballots", "vote_eligibilities", "vote_participations", "voting_options", "voting_sessions" }, tables.Select(t => t.Name).Order().ToArray());
        Assert.Equal(5, tables.Sum(t => t.ForeignKeys.Count));
        Assert.All(migration.UpOperations, op => Assert.True(op is CreateTableOperation or CreateIndexOperation));
        Assert.False(db.Database.HasPendingModelChanges());
        await using var h = new ContentTestHost(useVotingFake: true); using var admin = await h.InitializeAsync();
        var swagger = await Read<JsonElement>(await admin.GetAsync("/swagger/v1/swagger.json"));
        var paths = swagger.GetProperty("paths");
        foreach (var suffix in new[] { "", "/{sessionId}", "/{sessionId}/open", "/{sessionId}/close", "/{sessionId}/cancel",
            "/{sessionId}/publish-results", "/{sessionId}/results", "/available", "/{sessionId}/participation", "/{sessionId}/votes", "/{sessionId}/published-results" })
            Assert.True(paths.TryGetProperty("/api/tenants/{tenantId}/voting-sessions" + suffix, out _));
        Assert.DoesNotContain(paths.EnumerateObject(), p => p.Name.Contains("/ai-planning"));
    }
}
