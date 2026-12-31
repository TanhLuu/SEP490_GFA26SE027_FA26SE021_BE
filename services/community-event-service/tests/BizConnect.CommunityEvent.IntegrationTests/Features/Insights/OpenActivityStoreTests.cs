using BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadOpenActivities;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Surveys;
using BizConnect.CommunityEvent.Domain.Voting;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
using BizConnect.CommunityEvent.IntegrationTests.Common;
using BizConnect.CommunityEvent.IntegrationTests.Fixtures;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests.Features.Insights;

/// <summary>A care suggestion may only name something this member can really still join.</summary>
[Trait("Flow", "MF06")]
public sealed class OpenActivityStoreTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _company = Guid.NewGuid(), _membership = Guid.NewGuid();

    [Fact]
    public async Task OnlyEventsThatStillTakeThisMemberAreReturnedNearestFirst()
    {
        var tenant = await TenantAsync();
        using var data = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
        var now = Factory.Clock.GetUtcNow();
        Event Add(string title, int inDays, EventStatus status = EventStatus.OPEN, int capacity = 10, DateTimeOffset? closes = null)
        {
            var starts = now.AddDays(inDays);
            var e = new Event { EventId = Guid.NewGuid(), TenantId = tenant, Title = title, Visibility = ContentVisibility.MEMBERS_ONLY, Status = status,
                Capacity = capacity, StartsAt = starts, EndsAt = starts.AddHours(2), PaymentRequired = false, EventFormat = EventFormat.OFFLINE,
                VenueName = "Test venue", AddressText = "Test address", CreatedByAccountId = Guid.NewGuid(), CreatedAt = now.AddDays(-20), UpdatedAt = now.AddDays(-20),
                RegistrationOpensAt = now.AddDays(-10), RegistrationClosesAt = closes ?? starts.AddHours(-1) };
            db.Events.Add(e);
            return e;
        }
        void Register(Event e, Guid company, EventRegistrationStatus status) => db.EventRegistrations.Add(new EventRegistration { RegistrationId = Guid.NewGuid(),
            EventId = e.EventId, AccountId = Guid.NewGuid(), CompanyId = company, Status = status, RegisteredAt = now.AddDays(-2), Version = 1 });
        Add("Later", 20);
        Register(Add("Left it before", 5), _company, EventRegistrationStatus.CANCELLED);
        Register(Add("Already joined", 3), _company, EventRegistrationStatus.CONFIRMED);
        Register(Add("Full", 4, capacity: 1), Guid.NewGuid(), EventRegistrationStatus.CONFIRMED);
        Add("Registration over", 6, closes: now.AddHours(-1));
        Add("Not open yet", 7, EventStatus.PUBLISHED);
        Add("Cancelled", 8, EventStatus.CANCELLED);
        await db.SaveChangesAsync();

        var items = await ReadAsync(db, tenant);

        Assert.Equal([("EVENT", "Left it before"), ("EVENT", "Later")], items.Select(x => (x.Kind, x.Title)));
        Assert.Equal(now.AddDays(5), items[0].At!.Value, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task OnlySurveysAndVotesThisMemberHasNotAnsweredAreReturned()
    {
        var tenant = await TenantAsync();
        using var data = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
        var now = Factory.Clock.GetUtcNow();
        Guid Survey(string title, bool anonymous = false, SurveyAudienceType audience = SurveyAudienceType.ALL_MEMBERS, int closesInDays = 5)
        {
            var id = Guid.NewGuid();
            db.Surveys.Add(new Survey { SurveyId = id, TenantId = tenant, Title = title, Status = SurveyStatus.OPEN, AnonymousResponse = anonymous,
                OpensAt = now.AddDays(-10), ClosesAt = now.AddDays(closesInDays), CreatedByAccountId = Guid.NewGuid(), CreatedAt = now.AddDays(-10) });
            db.Add(new SurveyAudience { SurveyAudienceId = Guid.NewGuid(), SurveyId = id, AudienceType = audience,
                AudienceId = audience == SurveyAudienceType.ALL_MEMBERS ? null : Guid.NewGuid() });
            return id;
        }
        void Vote(string title, Guid membership, bool voted)
        {
            var session = new VotingSession { VotingSessionId = Guid.NewGuid(), TenantId = tenant, Title = title, Status = VotingSessionStatus.OPEN,
                OpensAt = now.AddDays(-1), ClosesAt = now.AddDays(2), ResultVisibility = VotingResultVisibility.INTERNAL_ONLY, DecisionRule = "NONE",
                EligibilitySnapshottedAt = now.AddDays(-1), CreatedAt = now.AddDays(-2), CreatedByAccountId = Guid.NewGuid() };
            var eligibility = new VoteEligibility { VoteEligibilityId = Guid.NewGuid(), VotingSessionId = session.VotingSessionId, MembershipId = membership, CreatedAt = now.AddDays(-1) };
            db.VotingSessions.Add(session);
            db.VoteEligibilities.Add(eligibility);
            db.VoteParticipations.Add(new VoteParticipation { VoteParticipationId = Guid.NewGuid(), VoteEligibilityId = eligibility.VoteEligibilityId,
                HasVoted = voted, VotedAt = voted ? now.AddHours(-1) : null });
        }
        Survey("Waiting for an answer");
        db.SurveyResponses.Add(new SurveyResponse { ResponseId = Guid.NewGuid(), SurveyId = Survey("Answered"), AccountId = Guid.NewGuid(), CompanyId = _company, SubmittedAt = now.AddDays(-1) });
        Survey("Anonymous", anonymous: true);
        Survey("For one package", audience: SurveyAudienceType.MEMBERSHIP_PACKAGE);
        Survey("Over", closesInDays: -1);
        Vote("Can vote", _membership, voted: false);
        Vote("Voted", _membership, voted: true);
        Vote("Not a voter", Guid.NewGuid(), voted: false);
        await db.SaveChangesAsync();

        var items = await ReadAsync(db, tenant);

        Assert.Equal([("SURVEY", "Waiting for an answer"), ("VOTE", "Can vote")], items.Select(x => (x.Kind, x.Title)));
    }

    private Task<IReadOnlyList<Application.Features.Insights.OpenActivity>> ReadAsync(CommunityEventDbContext db, Guid tenant) =>
        new OpenActivityStore(db, Factory.Clock).ReadAsync(new ReadOpenActivitiesQuery(tenant, _company, _membership), default);
}
