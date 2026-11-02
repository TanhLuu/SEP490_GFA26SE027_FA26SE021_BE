using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Application.Features.Voting.Commands.RecordBallot;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Voting;
using BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;
public sealed class Report5VotingTests(Report5Fixture fixture) : IClassFixture<Report5Fixture>
{
    [Fact(DisplayName = "IT-COMMUNITY-004: Concurrent votes use one persisted participation and one anonymous ballot")]
    public async Task Same_member_cannot_cast_two_ballots_across_connections()
    {
        var now = DateTimeOffset.UtcNow;
        var member = Guid.NewGuid();
        var session = VotingSessionRules.Create(Guid.NewGuid(), Guid.NewGuid(), new VotingConfiguration("Integration vote", null, now.AddMinutes(-1), now.AddHours(1), VotingResultVisibility.INTERNAL_ONLY, "HIGHEST_VOTES", null, [new("Accept", 0), new("Reject", 1)]), now);
        await using (var db = fixture.Open())
        {
            var repository = new VotingStore(db);
            await repository.CreateAsync(session, default);
            await repository.WithLockedAsync(session.TenantId, session.VotingSessionId, s =>
            {
                var snapshot = VotingSessionRules.Open(s!, [member], now);
                repository.AddSnapshot(snapshot, snapshot.Select(e => VoteParticipationRules.Create(e.VoteEligibilityId)).ToArray());
                return Task.FromResult(true);
            }, default);
        }

        async Task<bool> Cast()
        {
            await using var db = fixture.Open();
            var repository = new VotingStore(db);
            try
            {
                return await repository.WithLockedAsync(session.TenantId, session.VotingSessionId, async s =>
                {
                    await new RecordBallotCommandHandler(repository).Handle(new(s!, member, session.Options.First().VotingOptionId, now), default);
                    return true;
                }, default);
            }
            catch (ConflictException)
            {
                return false;
            }
        }

        var results = await Task.WhenAll(Cast(), Cast());
        Assert.Single(results, x => x);
        await using var read = fixture.Open();
        var eligibility = await read.VoteEligibilities.SingleAsync(x => x.VotingSessionId == session.VotingSessionId);
        Assert.Equal(member, eligibility.MembershipId);
        Assert.True((await read.VoteParticipations.SingleAsync(x => x.VoteEligibilityId == eligibility.VoteEligibilityId)).HasVoted);
        Assert.Equal(1, await read.Ballots.CountAsync(x => x.VotingSessionId == session.VotingSessionId));
        Assert.DoesNotContain(read.Model.FindEntityType(typeof(Ballot))!.GetProperties(), p => p.Name.Contains("membership", StringComparison.OrdinalIgnoreCase) || p.Name.Contains("company", StringComparison.OrdinalIgnoreCase) || p.Name.Contains("account", StringComparison.OrdinalIgnoreCase) || p.Name.Contains("participation", StringComparison.OrdinalIgnoreCase) || p.Name.Contains("eligibility", StringComparison.OrdinalIgnoreCase));
    }
}
