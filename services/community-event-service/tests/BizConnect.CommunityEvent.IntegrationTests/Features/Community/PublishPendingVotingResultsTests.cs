using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Domain.Voting;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using BizConnect.CommunityEvent.Infrastructure.Persistence.Migrations;
using BizConnect.CommunityEvent.IntegrationTests.Common;
using BizConnect.CommunityEvent.IntegrationTests.Fixtures;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests.Features.Community;

/// <summary>The manual "publish results" step is gone: sessions still waiting for it are published as of their close.</summary>
public sealed class PublishPendingVotingResultsTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task OnlySharedClosedSessionsStillWaitingArePublishedAtTheirClose()
    {
        var tenant = await TenantAsync();
        var now = Factory.Clock.GetUtcNow();
        var closedAt = now.AddDays(-3);
        closedAt = closedAt.AddTicks(-(closedAt.Ticks % TimeSpan.TicksPerMicrosecond));

        VotingSession Session(VotingResultVisibility visibility, bool close)
        {
            var request = new VotingWriteRequest("Biểu quyết cũ", now.AddDays(-5), now.AddDays(-4), visibility, Options: [new VotingOptionInput("Đồng ý"), new VotingOptionInput("Không")]);
            var session = VotingSessionRules.Create(tenant, Guid.NewGuid(), request.Configuration(), now.AddDays(-6));
            VotingSessionRules.Open(session, [Guid.NewGuid()], now.AddDays(-5));
            if (close)
            {
                VotingSessionRules.Close(session, closedAt);
                // Closed before results were published with the close.
                session.PublishedAt = null;
            }

            return session;
        }

        var waiting = Session(VotingResultVisibility.PUBLISHED_AFTER_CLOSE, close: true);
        var internalOnly = Session(VotingResultVisibility.INTERNAL_ONLY, close: true);
        var stillOpen = Session(VotingResultVisibility.PUBLISHED_AFTER_CLOSE, close: false);
        var alreadyPublished = Session(VotingResultVisibility.PUBLISHED_AFTER_CLOSE, close: true);
        alreadyPublished.PublishedAt = closedAt.AddHours(1);

        using var data = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
        db.VotingSessions.AddRange(waiting, internalOnly, stillOpen, alreadyPublished);
        await db.SaveChangesAsync();

        var sql = new PublishPendingVotingResults().UpOperations.OfType<SqlOperation>().Single().Sql;
        await db.Database.ExecuteSqlRawAsync(sql);

        var published = await db.VotingSessions.AsNoTracking().ToDictionaryAsync(s => s.VotingSessionId, s => s.PublishedAt);
        Assert.Equal(closedAt, published[waiting.VotingSessionId]);
        Assert.Null(published[internalOnly.VotingSessionId]);
        Assert.Null(published[stillOpen.VotingSessionId]);
        Assert.Equal(closedAt.AddHours(1), published[alreadyPublished.VotingSessionId]);
    }
}
