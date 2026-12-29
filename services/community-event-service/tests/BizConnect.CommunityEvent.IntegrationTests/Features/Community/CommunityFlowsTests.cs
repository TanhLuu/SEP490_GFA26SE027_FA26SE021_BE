using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Features.Maintenance.Commands.AdvanceCommunityLifecycle;
using BizConnect.CommunityEvent.Application.Features.Notices;
using BizConnect.CommunityEvent.Application.Features.Notices.Commands.DispatchNoticeDelivery;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Voting;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using BizConnect.CommunityEvent.IntegrationTests.Common;
using BizConnect.CommunityEvent.IntegrationTests.Fixtures;
using BizConnect.Tenancy;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests.Features.Community;
public sealed class CommunityFlowsTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task ScheduledVotingIsSnapshottedAtOpenAndThenAppearsInPendingAvailable()
    {
        var tenant = await TenantAsync();
        Authenticate(tenant);
        var now = Factory.Clock.GetUtcNow();
        var opensAt = now.AddMinutes(5);
        var closesAt = now.AddHours(1);

        using var created = await Client.PostAsJsonAsync($"/api/tenants/{tenant}/voting-sessions", new
        {
            title = "Scheduled voting",
            opensAt,
            closesAt,
            resultVisibility = VotingResultVisibility.INTERNAL_ONLY,
            decisionRule = "NONE",
            minimumTurnoutPercent = 50,
            options = new[] { new { optionText = "Yes" }, new { optionText = "No" } }
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var draft = await created.Content.ReadFromJsonAsync<JsonElement>();
        var sessionId = draft.GetProperty("votingSessionId").GetGuid();

        using var opened = await Client.PostAsJsonAsync($"/api/tenants/{tenant}/voting-sessions/{sessionId}/open", new { });
        Assert.Equal(HttpStatusCode.OK, opened.StatusCode);
        var openedBody = await opened.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("OPEN", openedBody.GetProperty("status").GetString());
        Assert.True(openedBody.GetProperty("eligibilitySnapshottedAt").ValueKind == JsonValueKind.Null);
        Assert.Equal("SCHEDULED", openedBody.GetProperty("phase").GetString());
        Assert.Equal(0, openedBody.GetProperty("eligibilitySnapshotFailures").GetInt32());

        Authenticate(tenant, owner: true);
        using (var before = await Client.GetAsync($"/api/tenants/{tenant}/voting-sessions/available?view=pending"))
        {
            Assert.Equal(HttpStatusCode.OK, before.StatusCode);
            var body = await before.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Empty(body.GetProperty("items").EnumerateArray());
        }

        Factory.Clock.Advance(TimeSpan.FromMinutes(5));
        using (TenantData.ForTenant(tenant))
        using (var worker = Factory.Services.CreateScope())
        {
            await worker.ServiceProvider.GetRequiredService<ISender>().Send(new AdvanceCommunityLifecycleCommand());
        }

        Guid optionId;
        using (var data = TenantData.ForTenant(tenant))
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
            var session = await db.VotingSessions.SingleAsync(s => s.VotingSessionId == sessionId);
            Assert.Equal(VotingSessionStatus.OPEN, session.Status);
            Assert.Equal(opensAt.AddTicks(-(opensAt.Ticks % TimeSpan.TicksPerMicrosecond)), session.EligibilitySnapshottedAt);
            var eligibility = await db.VoteEligibilities.SingleAsync(e => e.VotingSessionId == sessionId);
            Assert.Equal(Factory.Iam.Membership, eligibility.MembershipId);
            Assert.True(await db.VoteParticipations.AnyAsync(p => p.VoteEligibilityId == eligibility.VoteEligibilityId && !p.HasVoted));
            optionId = await db.VotingOptions.Where(o => o.VotingSessionId == sessionId)
                .OrderBy(o => o.SortOrder).Select(o => o.VotingOptionId).FirstAsync();
        }

        using var available = await Client.GetAsync($"/api/tenants/{tenant}/voting-sessions/available?view=pending");
        Assert.Equal(HttpStatusCode.OK, available.StatusCode);
        var pending = await available.Content.ReadFromJsonAsync<JsonElement>();
        var summary = Assert.Single(pending.GetProperty("items").EnumerateArray());
        Assert.Equal(sessionId, summary.GetProperty("votingSessionId").GetGuid());
        Assert.Equal("OPEN", summary.GetProperty("status").GetString());
        Assert.Equal("VOTING", summary.GetProperty("phase").GetString());
        Assert.False(summary.GetProperty("hasVoted").GetBoolean());

        using var vote = await Client.PostAsJsonAsync(
            $"/api/tenants/{tenant}/voting-sessions/{sessionId}/votes",
            new CastVoteRequest(optionId));
        Assert.Equal(HttpStatusCode.OK, vote.StatusCode);

        using var pendingAfterVote = await Client.GetAsync($"/api/tenants/{tenant}/voting-sessions/available?view=pending");
        Assert.Equal(HttpStatusCode.OK, pendingAfterVote.StatusCode);
        var noLongerPending = await pendingAfterVote.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Empty(noLongerPending.GetProperty("items").EnumerateArray());

        using var voted = await Client.GetAsync($"/api/tenants/{tenant}/voting-sessions/available?view=voted");
        Assert.Equal(HttpStatusCode.OK, voted.StatusCode);
        var votedBody = await voted.Content.ReadFromJsonAsync<JsonElement>();
        var votedSummary = Assert.Single(votedBody.GetProperty("items").EnumerateArray());
        Assert.Equal(sessionId, votedSummary.GetProperty("votingSessionId").GetGuid());
        Assert.True(votedSummary.GetProperty("hasVoted").GetBoolean());
    }

    [Fact]
    public async Task DueVotingDoesNotStarveSessionsPastTheFirstHundred()
    {
        var tenant = await TenantAsync();
        using var data = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
        var now = Factory.Clock.GetUtcNow();
        for (var i = 0; i < 101; i++)
        {
            db.VotingSessions.Add(new VotingSession
            {
                VotingSessionId = Guid.NewGuid(), TenantId = tenant, CreatedByAccountId = Guid.NewGuid(), CreatedAt = now.AddMinutes(-i),
                Title = $"Due vote {i}", Status = VotingSessionStatus.OPEN, OpensAt = now.AddMinutes(-i), ClosesAt = now.AddHours(1),
                ResultVisibility = VotingResultVisibility.INTERNAL_ONLY, DecisionRule = "NONE"
            });
        }
        await db.SaveChangesAsync();

        var due = await new Infrastructure.Persistence.Stores.CommunityMaintenanceStore(db).DueVotingAsync(now, default);

        Assert.Equal(101, due.Count);
    }
    [Fact]
    public async Task ShortWindowsDoNotBlockLongerSurveyAndVotingReminders()
    {
        var tenant = await TenantAsync();
        using var data = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
        var now = Factory.Clock.GetUtcNow();
        for (var i = 0; i <= 50; i++)
        {
            var opens = i == 50 ? now.AddDays(-2) : now.AddHours(-1);
            var closes = now.AddMinutes(i + 1);
            db.Surveys.Add(new()
            {
                SurveyId = Guid.NewGuid(), TenantId = tenant, CreatedByAccountId = Guid.NewGuid(), CreatedAt = opens,
                Title = $"Survey {i}", OpensAt = opens, ClosesAt = closes, Status = SurveyStatus.OPEN
            });
            db.VotingSessions.Add(new()
            {
                VotingSessionId = Guid.NewGuid(), TenantId = tenant, CreatedByAccountId = Guid.NewGuid(), CreatedAt = opens,
                Title = $"Vote {i}", OpensAt = opens, ClosesAt = closes, EligibilitySnapshottedAt = opens,
                Status = VotingSessionStatus.OPEN, ResultVisibility = VotingResultVisibility.INTERNAL_ONLY, DecisionRule = "NONE"
            });
        }
        await db.SaveChangesAsync();
        var store = new Infrastructure.Persistence.Stores.CommunityMaintenanceStore(db);
        var due = await store.DueRemindersAsync(now, default);
        Assert.Equal(new[] { "Survey 50", "Vote 50" }, due.Select(x => x.Title).Order());
    }

    [Fact, Trait("Flow", "MF04")]
    public async Task PaidCancellationRemainsDiscoverableInANewScope()
    {
        var tenant = await TenantAsync();
        var item = await SeedEventAsync(tenant, paid: true);
        Authenticate(tenant);
        using var data = TenantData.ForTenant(tenant);
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
            db.EventRegistrations.Add(new EventRegistration
            {
                RegistrationId = Guid.NewGuid(), EventId = item.EventId, AccountId = Factory.Iam.Account,
                CompanyId = Factory.Iam.Company, MembershipId = Factory.Iam.Membership,
                Status = EventRegistrationStatus.CONFIRMED, RegisteredAt = Factory.Clock.GetUtcNow()
            });
            await db.SaveChangesAsync();
        }
        Factory.External.CancellationUnavailable = true;
        using var response = await Client.PostAsJsonAsync($"/api/tenants/{tenant}/events/{item.EventId}/cancel",
            new { version = item.Version, reason = "Venue unavailable" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using (var check = Factory.Services.CreateScope())
        {
            var db = check.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
            Assert.Equal(EventStatus.CANCELLING, (await db.Events.SingleAsync()).Status);
            Assert.Equal(EventRegistrationStatus.CONFIRMED, (await db.EventRegistrations.SingleAsync()).Status);
        }
        Factory.External.CancellationUnavailable = false;
        using var worker = Factory.Services.CreateScope();
        await worker.ServiceProvider.GetRequiredService<ISender>().Send(new AdvanceCommunityLifecycleCommand());
        using var other = Factory.Services.CreateScope();
        var persisted = other.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
        Assert.Equal(EventStatus.CANCELLED, (await persisted.Events.SingleAsync()).Status);
        Assert.Equal(EventRegistrationStatus.CANCELLED, (await persisted.EventRegistrations.SingleAsync()).Status);
    }

    [Theory]
    [InlineData(false, VotingResultVisibility.PUBLISHED_AFTER_CLOSE, false)]
    [InlineData(true, VotingResultVisibility.PUBLISHED_AFTER_CLOSE, false)]
    [InlineData(false, VotingResultVisibility.INTERNAL_ONLY, false)]
    [InlineData(true, VotingResultVisibility.INTERNAL_ONLY, false)]
    [InlineData(true, VotingResultVisibility.PUBLISHED_AFTER_CLOSE, true)]
    public async Task ClosingVoting_PersistsVisibilityAndQueuesOneNoticeWhenShared(bool due, VotingResultVisibility visibility, bool closeConcurrently)
    {
        var tenant = await TenantAsync();
        Authenticate(tenant);
        using var data = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
        var now = Factory.Clock.GetUtcNow();
        var session = new VotingSession
        {
            VotingSessionId = Guid.NewGuid(), TenantId = tenant, Title = "Voting results",
            Status = VotingSessionStatus.OPEN, OpensAt = now.AddHours(-1), ClosesAt = due ? now : now.AddHours(1),
            ResultVisibility = visibility, DecisionRule = "NONE", MinimumTurnoutPercent = 50,
            EligibilitySnapshottedAt = now.AddHours(-1), CreatedAt = now.AddDays(-1), CreatedByAccountId = Factory.Iam.Account
        };
        var eligibility = new VoteEligibility { VoteEligibilityId = Guid.NewGuid(), VotingSessionId = session.VotingSessionId, MembershipId = Factory.Iam.Membership, CreatedAt = now.AddHours(-1) };
        db.VotingSessions.Add(session);
        db.VoteEligibilities.Add(eligibility);
        db.VoteParticipations.Add(new VoteParticipation { VoteParticipationId = Guid.NewGuid(), VoteEligibilityId = eligibility.VoteEligibilityId });
        await db.SaveChangesAsync();
        var route = $"/api/tenants/{tenant}/voting-sessions/{session.VotingSessionId}";

        if (due)
        {
            using var worker = Factory.Services.CreateScope();
            var sweep = worker.ServiceProvider.GetRequiredService<ISender>().Send(new AdvanceCommunityLifecycleCommand());
            if (closeConcurrently)
            {
                using var competingClose = await Client.PostAsync($"{route}/close", null);
                Assert.Contains(competingClose.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict });
            }
            await sweep;
        }
        else
        {
            using var unexplained = await Client.PostAsync($"{route}/close", null);
            Assert.Equal(HttpStatusCode.BadRequest, unexplained.StatusCode);
            using var closed = await Client.PostAsJsonAsync($"{route}/close", new { reason = "Đã đủ số phiếu" });
            Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        }

        using var duplicate = await Client.PostAsync($"{route}/close", null);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        await db.Entry(session).ReloadAsync();
        Assert.Equal(VotingSessionStatus.CLOSED, session.Status);
        Assert.Equal(now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond)), session.ClosedAt);
        // Closing early also tells voters why (VOTING_UPDATED); only the result notice is checked here.
        var notices = (await db.OutboxMessages.Where(m => m.AggregateId == session.VotingSessionId).ToListAsync()).Where(m => !m.Payload.Contains("VOTING_UPDATED")).ToList();
        Authenticate(tenant, owner: true);
        var history = await Client.GetFromJsonAsync<JsonElement>($"/api/tenants/{tenant}/voting-sessions/available?view=closed");
        var summary = Assert.Single(history.GetProperty("items").EnumerateArray());
        var participation = await Client.GetFromJsonAsync<JsonElement>($"{route}/participation");
        foreach (var response in new[] { summary, participation })
        {
            Assert.Equal(session.VotingSessionId, response.GetProperty("votingSessionId").GetGuid());
            Assert.Equal(session.ClosesAt, response.GetProperty("closesAt").GetDateTimeOffset());
            Assert.Equal(session.ClosedAt, response.GetProperty("closedAt").GetDateTimeOffset());
        }
        Assert.Equal(visibility.ToString(), participation.GetProperty("resultVisibility").GetString());
        using var results = await Client.GetAsync($"{route}/published-results");
        if (visibility == VotingResultVisibility.INTERNAL_ONLY)
        {
            Assert.Null(session.PublishedAt);
            Assert.Empty(notices);
            Assert.Equal(HttpStatusCode.NotFound, results.StatusCode);
            return;
        }
        Assert.Equal(session.ClosedAt, session.PublishedAt);
        Assert.Contains("VOTING_RESULTS_PUBLISHED", Assert.Single(notices).Payload);
        Assert.Equal(HttpStatusCode.OK, results.StatusCode);
        var tally = await results.Content.ReadFromJsonAsync<VotingResults>();
        Assert.NotNull(tally);
        Assert.Equal(1, tally.TotalEligible);
        Assert.Equal(0, tally.TotalVotesCast);
        Assert.False(tally.QuorumReached);
        Assert.False(tally.Recognized);
    }

    [Fact]
    public async Task SecretBallot_HasNoVoterIdentity_AndDuplicateVoteIsRejected()
    {
        var tenant = await TenantAsync(); Authenticate(tenant, true);
        using var data = TenantData.ForTenant(tenant); using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>(); var now = Factory.Clock.GetUtcNow();
        var session = new VotingSession { VotingSessionId = Guid.NewGuid(), TenantId = tenant, Title = "Secret ballot",
            Status = VotingSessionStatus.OPEN, OpensAt = now.AddHours(-1), ClosesAt = now.AddHours(1),
            DecisionRule = "NONE", MinimumTurnoutPercent = 50, CreatedByAccountId = Guid.NewGuid(), CreatedAt = now };
        var option = new VotingOption { VotingOptionId = Guid.NewGuid(), VotingSessionId = session.VotingSessionId, OptionText = "Yes" };
        var eligibility = new VoteEligibility { VoteEligibilityId = Guid.NewGuid(), VotingSessionId = session.VotingSessionId, MembershipId = Factory.Iam.Membership, CreatedAt = now };
        db.VotingSessions.Add(session); db.VotingOptions.Add(option); db.VoteEligibilities.Add(eligibility);
        db.VoteParticipations.Add(new VoteParticipation { VoteParticipationId = Guid.NewGuid(), VoteEligibilityId = eligibility.VoteEligibilityId });
        await db.SaveChangesAsync();
        var route = $"/api/tenants/{tenant}/voting-sessions/{session.VotingSessionId}/votes";
        using var first = await Client.PostAsJsonAsync(route, new CastVoteRequest(option.VotingOptionId));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using var second = await Client.PostAsJsonAsync(route, new CastVoteRequest(option.VotingOptionId));
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Single(await db.Ballots.ToListAsync());
        var columns = await db.Database.SqlQueryRaw<string>("SELECT column_name AS \"Value\" FROM information_schema.columns WHERE table_schema={0} AND table_name={1}",
            TenantSchemaNames.For(tenant), db.Model.FindEntityType(typeof(Ballot))!.GetTableName()!).ToListAsync();
        Assert.DoesNotContain("account_id", columns); Assert.DoesNotContain("membership_id", columns);
        Assert.DoesNotContain("vote_eligibility_id", columns); Assert.DoesNotContain("company_id", columns);
    }
    [Fact, Trait("Flow", "MF04")]
    public async Task FullEvent_PutsNewRegistrationOnWaitlist()
    {
        var tenant = await TenantAsync(); var e = await SeedEventAsync(tenant); Authenticate(tenant, true);
        using var data = TenantData.ForTenant(tenant); using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
        db.EventRegistrations.Add(new EventRegistration { RegistrationId = Guid.NewGuid(), EventId = e.EventId, AccountId = Guid.NewGuid(),
            CompanyId = Guid.NewGuid(), MembershipId = Guid.NewGuid(), Status = EventRegistrationStatus.CONFIRMED, RegisteredAt = Factory.Clock.GetUtcNow() });
        await db.SaveChangesAsync();
        using var response = await Client.PostAsJsonAsync($"/api/tenants/{tenant}/events/{e.EventId}/registrations", new {});
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(EventRegistrationStatus.WAITLISTED, (await db.EventRegistrations.AsNoTracking().SingleAsync(x => x.AccountId == Factory.Iam.Account)).Status);
    }
    [Fact, Trait("Flow", "MF04")]
    public async Task PaidEvent_HoldsSeatForFifteenMinutes()
    {
        var tenant = await TenantAsync(); var e = await SeedEventAsync(tenant, true); Authenticate(tenant, true);
        using var response = await Client.PostAsJsonAsync($"/api/tenants/{tenant}/events/{e.EventId}/registrations", new {});
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var data = TenantData.ForTenant(tenant); using var scope = Factory.Services.CreateScope();
        var row = await scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>().EventRegistrations.SingleAsync();
        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, row.Status);
        Assert.Equal(Factory.Clock.GetUtcNow().ToUnixTimeSeconds() + 900, row.HoldExpiresAt!.Value.ToUnixTimeSeconds());
    }
    [Fact, Trait("Flow", "MF04")]
    public async Task VenueCheckInDuringEvent_CreatesAttendance()
    {
        var tenant = await TenantAsync(); var e = await SeedEventAsync(tenant, duringEvent: true); Authenticate(tenant, true);
        using var data = TenantData.ForTenant(tenant); using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
        db.EventRegistrations.Add(new EventRegistration { RegistrationId = Guid.NewGuid(), EventId = e.EventId, AccountId = Factory.Iam.Account,
            CompanyId = Factory.Iam.Company, MembershipId = Factory.Iam.Membership, Status = EventRegistrationStatus.CONFIRMED, RegisteredAt = Factory.Clock.GetUtcNow() });
        await db.SaveChangesAsync();
        var code = VenueCodes.Issue(Factory.External.Key, tenant, e.EventId, Factory.Clock.GetUtcNow()).Code;
        using var response = await Client.PostAsJsonAsync($"/api/tenants/{tenant}/events/{e.EventId}/check-in/venue", new VenueCheckInRequest(code));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.Single(await db.Attendances.ToListAsync());
    }
    [Fact, Trait("Flow", "MF04")]
    public async Task VenueCheckInBeforeEvent_IsRejected()
    {
        var tenant = await TenantAsync(); var e = await SeedEventAsync(tenant); Authenticate(tenant, true);
        using var data = TenantData.ForTenant(tenant); using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
        db.EventRegistrations.Add(new EventRegistration { RegistrationId = Guid.NewGuid(), EventId = e.EventId, AccountId = Factory.Iam.Account,
            CompanyId = Factory.Iam.Company, MembershipId = Factory.Iam.Membership, Status = EventRegistrationStatus.CONFIRMED, RegisteredAt = Factory.Clock.GetUtcNow() });
        await db.SaveChangesAsync();
        var code = VenueCodes.Issue(Factory.External.Key, tenant, e.EventId, Factory.Clock.GetUtcNow()).Code;
        using var response = await Client.PostAsJsonAsync($"/api/tenants/{tenant}/events/{e.EventId}/check-in/venue", new VenueCheckInRequest(code));
        await AssertErrorAsync(response, HttpStatusCode.Conflict); Assert.Empty(await db.Attendances.ToListAsync());
    }
    [Fact]
    public async Task SentNotice_FreezesRecipientsDespiteLaterAudienceChange()
    {
        var tenant = await TenantAsync(); Authenticate(tenant);
        var original = new NoticeOwner(Guid.NewGuid(), Guid.NewGuid()); Factory.External.Owners.Add(original);
        using var sent = await Client.PostAsJsonAsync($"/api/tenants/{tenant}/notices", new NoticeWriteRequest("Notice", "Body", NoticePriority.NORMAL, NoticeAudienceType.ALL_MEMBERS));
        Assert.Equal(HttpStatusCode.Created, sent.StatusCode);
        using var data = TenantData.ForTenant(tenant); using var scope = Factory.Services.CreateScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        Assert.True(await mediator.Send(new DispatchNoticeDeliveryCommand()));
        Factory.External.Owners.Clear(); Factory.External.Owners.Add(new(Guid.NewGuid(), Guid.NewGuid()));
        Assert.False(await mediator.Send(new DispatchNoticeDeliveryCommand()));
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
        var recipient = Assert.Single(await db.NoticeRecipients.ToListAsync()); Assert.Equal(original.AccountId, recipient.AccountId);
        Assert.Equal(1, Factory.External.NoticeCalls); Assert.Equal(NoticeStatus.SENT, (await db.AssociationNotices.SingleAsync()).Status);
    }
    [Fact]
    public async Task NoticeReminderBeforeTwentyFourHours_IsRejected()
    {
        var tenant = await TenantAsync(); var notice = await SeedNoticeAsync(tenant, 1, Factory.Clock.GetUtcNow()); Authenticate(tenant);
        using var response = await Client.PostAsJsonAsync($"/api/tenants/{tenant}/notices/{notice.NoticeId}/reminders", new NoticeReminderRequest(notice.Version));
        await AssertErrorAsync(response, HttpStatusCode.BadRequest, "NOTICE_REMINDER_TOO_SOON");
    }
    [Fact]
    public async Task FourthNoticeReminder_IsRejected()
    {
        var tenant = await TenantAsync(); var notice = await SeedNoticeAsync(tenant, 3, Factory.Clock.GetUtcNow().AddDays(-2)); Authenticate(tenant);
        using var response = await Client.PostAsJsonAsync($"/api/tenants/{tenant}/notices/{notice.NoticeId}/reminders", new NoticeReminderRequest(notice.Version));
        await AssertErrorAsync(response, HttpStatusCode.BadRequest, "NOTICE_REMINDER_LIMIT");
    }
    [Fact]
    public async Task NoticeData_IsolatedBetweenAssociationSchemas()
    {
        var tenantA = await TenantAsync(); var tenantB = await TenantAsync();
        var noticeA = await SeedNoticeAsync(tenantA); var noticeB = await SeedNoticeAsync(tenantB); Authenticate(tenantA);
        using var first = await Client.GetAsync($"/api/tenants/{tenantA}/notices");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using var pageA = JsonDocument.Parse(await first.Content.ReadAsStringAsync());
        Assert.Contains(noticeA.NoticeId.ToString(), pageA.RootElement.ToString());
        Assert.DoesNotContain(noticeB.NoticeId.ToString(), pageA.RootElement.ToString());
        Authenticate(tenantB);
        using var second = await Client.GetAsync($"/api/tenants/{tenantB}/notices");
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.DoesNotContain(noticeA.NoticeId.ToString(), await second.Content.ReadAsStringAsync());
    }
}
