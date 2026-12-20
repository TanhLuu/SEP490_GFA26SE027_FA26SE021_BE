using System.Net;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Features.Maintenance.Commands.AdvanceCommunityLifecycle;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Voting;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using BizConnect.CommunityEvent.IntegrationTests.Common;
using BizConnect.CommunityEvent.IntegrationTests.Fixtures;
using BizConnect.Tenancy;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests.Features.Community;

/// <summary>Taking a voter list on PostgreSQL: the lifecycle sweep and an organizer's "take now" racing for the same
/// session, and a failed save that must neither leak into the rest of the sweep nor go unrecorded.</summary>
public sealed class VoterListTakingTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    private VotingSession StartedWithoutVoterList(Guid tenant, DateTimeOffset opensAt, string title)
    {
        var now = Factory.Clock.GetUtcNow();
        return new VotingSession
        {
            VotingSessionId = Guid.NewGuid(), TenantId = tenant, Title = title, Status = VotingSessionStatus.OPEN,
            OpensAt = opensAt, ClosesAt = now.AddHours(1), ResultVisibility = VotingResultVisibility.INTERNAL_ONLY, DecisionRule = "NONE",
            CreatedAt = now.AddDays(-1), CreatedByAccountId = Factory.Iam.Account
        };
    }

    private static async Task<List<string>> OpenedNoticesAsync(CommunityEventDbContext db, Guid session) =>
        (await db.OutboxMessages.AsNoTracking().Where(m => m.AggregateId == session).Select(m => m.Payload).ToListAsync())
            .Where(p => p.Contains("VOTING_OPENED")).ToList();

    [Fact]
    public async Task SweepAndOrganizersTakingTheListTogether_TakeItOnceAndInviteOnce()
    {
        var tenant = await TenantAsync();
        Authenticate(tenant);
        using var data = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
        var session = StartedWithoutVoterList(tenant, Factory.Clock.GetUtcNow().AddMinutes(-1), "Concurrent voter list");
        db.VotingSessions.Add(session);
        await db.SaveChangesAsync();
        var route = $"/api/tenants/{tenant}/voting-sessions/{session.VotingSessionId}/voter-list";

        using var worker = Factory.Services.CreateScope();
        var sweep = worker.ServiceProvider.GetRequiredService<ISender>().Send(new AdvanceCommunityLifecycleCommand());
        var clicks = Enumerable.Range(0, 3).Select(_ => Client.PostAsync(route, null)).ToArray();
        await sweep;
        foreach (var click in clicks)
        {
            using var response = await click;
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal("VOTING", body.RootElement.GetProperty("phase").GetString());
        }

        var stored = await db.VotingSessions.AsNoTracking().SingleAsync(s => s.VotingSessionId == session.VotingSessionId);
        Assert.NotNull(stored.EligibilitySnapshottedAt);
        var eligibility = await db.VoteEligibilities.AsNoTracking().Where(e => e.VotingSessionId == session.VotingSessionId).ToListAsync();
        Assert.Equal(Factory.Iam.Membership, Assert.Single(eligibility).MembershipId);
        Assert.Equal(1, await db.VoteParticipations.CountAsync(p => p.VoteEligibilityId == eligibility[0].VoteEligibilityId));
        Assert.Single(await OpenedNoticesAsync(db, session.VotingSessionId));
    }

    [Fact]
    public async Task VoterListThatFailsToSave_IsRecordedAndDoesNotSpoilTheNextSessionInTheSweep()
    {
        var tenant = await TenantAsync();
        using var data = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
        var now = Factory.Clock.GetUtcNow();
        // The sweep handles sessions by start time: the broken one comes first.
        var broken = StartedWithoutVoterList(tenant, now.AddMinutes(-2), "Broken voter list");
        var healthy = StartedWithoutVoterList(tenant, now.AddMinutes(-1), "Healthy voter list");
        db.VotingSessions.AddRange(broken, healthy);
        // A stray row for the same membership makes inserting the broken session's list violate its unique index.
        db.VoteEligibilities.Add(new VoteEligibility { VoteEligibilityId = Guid.NewGuid(), VotingSessionId = broken.VotingSessionId, MembershipId = Factory.Iam.Membership, CreatedAt = now });
        await db.SaveChangesAsync();

        using (var worker = Factory.Services.CreateScope())
            await worker.ServiceProvider.GetRequiredService<ISender>().Send(new AdvanceCommunityLifecycleCommand());

        var sessions = await db.VotingSessions.AsNoTracking().ToDictionaryAsync(s => s.VotingSessionId);
        var failed = sessions[broken.VotingSessionId];
        Assert.Null(failed.EligibilitySnapshottedAt);
        Assert.Equal((1, "VOTER_LIST_FAILED"), (failed.EligibilitySnapshotFailures, failed.EligibilitySnapshotError));
        Assert.Empty(await OpenedNoticesAsync(db, broken.VotingSessionId));

        var taken = sessions[healthy.VotingSessionId];
        Assert.NotNull(taken.EligibilitySnapshottedAt);
        Assert.Equal(0, taken.EligibilitySnapshotFailures);
        Assert.Single(await db.VoteEligibilities.AsNoTracking().Where(e => e.VotingSessionId == healthy.VotingSessionId).ToListAsync());
        Assert.Single(await OpenedNoticesAsync(db, healthy.VotingSessionId));
    }
}
