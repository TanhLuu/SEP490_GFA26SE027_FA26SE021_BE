using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Voting.Commands.RecordBallot;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Domain.Voting;
using BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;

// Feature 10 "Community content, voting and events" of the Test Report.
public sealed class ContentVotingTests(CommunityDatabase fixture) : IClassFixture<CommunityDatabase>
{
    private static Article Article() => ArticleRules.Create(Guid.NewGuid(), Guid.NewGuid(), "Tin kiểm thử", null, "Nội dung kiểm thử", ContentVisibility.MEMBERS_ONLY, [], DateTimeOffset.UtcNow);

    [Fact(DisplayName = "IT-COMMUNITY-001: Two concurrent votes by one member record one participation and one ballot with no voter identity")]
    public async Task IT_COMMUNITY_001_OneMemberCastsOneAnonymousBallot()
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

    [Fact(DisplayName = "IT-COMMUNITY-002: A second editor holding an old article version cannot overwrite the newer content")]
    public async Task IT_COMMUNITY_002_StaleArticleEditIsRefused()
    {
        await using var db = fixture.Open();
        var article = Article();
        db.Add(article);
        await db.SaveChangesAsync();
        await using var stale = fixture.Open();
        var copy = await stale.Articles.SingleAsync(x => x.ArticleId == article.ArticleId);
        ArticleRules.Update(article, "Bản mới", null, "Nội dung mới", ContentVisibility.MEMBERS_ONLY, [], DateTimeOffset.UtcNow);
        await db.SaveChangesAsync();
        ArticleRules.Update(copy, "Bản cũ", null, "Ghi đè", ContentVisibility.MEMBERS_ONLY, [], DateTimeOffset.UtcNow);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => stale.SaveChangesAsync());
        await using var read = fixture.Open();
        Assert.Equal("Bản mới", (await read.Articles.SingleAsync(x => x.ArticleId == article.ArticleId)).Title);
    }
}
