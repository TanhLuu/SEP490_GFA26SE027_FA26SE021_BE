using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Meetings;
using BizConnect.B2BNetworking.Domain;
using Xunit;
using System.Text;
using System.Security.Cryptography;
using BizConnect.B2BNetworking.Application.Outcomes;
using BizConnect.B2BNetworking.Application.BusinessCards;
using System.Text.Json;
using BizConnect.B2BNetworking.Application.Matching;
using BizConnect.B2BNetworking.Application.Recommendations;
namespace BizConnect.B2BNetworking.UnitTests;

public sealed class MeetingOutcomeQrAiPolicyTests
{
    [Fact]
    public async Task Meeting_Outcome_Qr_AndAiSafetyPolicies_AreEnforced()
    {
        await new MeetingPolicies().AssertAsync();
        await new OutcomeCardPolicies().AssertAsync();
        await new MatchingPolicies().AssertAsync();
    }
}

internal sealed class MeetingPolicies
{
    internal async Task AssertAsync()
    {
        // Validation: Online Offline Utc And Bounded Coordination
        {
            foreach (var invalid in new[] { "", "file:///secret", "ftp://meeting.test", "javascript:alert(1)", "https://user:password@meeting.test", new string('x', 1001) })
                Assert.Throws<MeetingRuleViolation>(() => MeetingRules.Schedule("ONLINE", null, invalid, Now.AddHours(1), Now.AddHours(2), Now));
            Assert.Throws<MeetingRuleViolation>(() => MeetingRules.Schedule("HYBRID", "office", "https://meeting.test", Now.AddHours(1), Now.AddHours(2), Now));
            Assert.Throws<MeetingRuleViolation>(() => MeetingRules.Schedule("OFFLINE", "", null, Now.AddHours(1), Now.AddHours(2), Now));
            Assert.Throws<MeetingRuleViolation>(() => MeetingRules.Schedule("OFFLINE", "office", "https://meeting.test", Now.AddHours(1), Now.AddHours(2), Now));
            Assert.Throws<MeetingRuleViolation>(() => MeetingRules.Schedule("ONLINE", null, "https://meeting.test", Now, Now.AddHours(1), Now));
            Assert.Throws<MeetingRuleViolation>(() => MeetingRules.Schedule("ONLINE", null, "https://meeting.test", Now.AddHours(2), Now.AddHours(1), Now));
            Assert.Throws<MeetingRuleViolation>(() => Meeting.Create(Guid.NewGuid(), Guid.NewGuid(), new string('x', 251), null, "OFFLINE", "office", null, Now.AddHours(1), Now.AddHours(2), Now));
            var meeting = Meeting.Create(Guid.NewGuid(), Guid.NewGuid(), "offline", null, "OFFLINE", "office", null,
                Now.AddHours(1).ToOffset(TimeSpan.FromHours(7)), Now.AddHours(2), Now);
            Assert.Equal(TimeSpan.Zero, meeting.StartsAt.Offset); Assert.Equal(0, meeting.Version);
        }
        // Creation Authorization: Only Trusted Connected Company Owner
        {
            var a = Guid.NewGuid(); var b = Guid.NewGuid(); var connection = Connection.Request(a, b, Now); var owner = new Actor(a);
            Assert.Equal(409, Assert.Throws<RequestFailure>(() => MeetingPolicy.AuthorizeCreation(owner, a, connection)).Status);
            connection.Transition(b, "CONNECTED", 0, Now); MeetingPolicy.AuthorizeCreation(owner, a, connection);
            var third = Guid.NewGuid();
            Assert.Equal(403, Assert.Throws<RequestFailure>(() => MeetingPolicy.AuthorizeCreation(new Actor(third), third, connection)).Status);
            Assert.Throws<RequestFailure>(() => MeetingPolicy.AuthorizeCreation(new Actor(a, "ASSOCIATION_ADMIN"), a, connection));
            connection.Transition(a, "CLOSED", 1, Now);
            Assert.Throws<RequestFailure>(() => MeetingPolicy.AuthorizeCreation(owner, a, connection));
        }
        // Participant Verification: Third Company And Missing Production Contract Fail Closed
        {
            var a = Guid.NewGuid(); var c = Connection.Request(a, Guid.NewGuid(), Now);
            MeetingPolicy.RequireParticipantCompany(new(a, Guid.NewGuid()), c);
            Assert.Throws<RequestFailure>(() => MeetingPolicy.RequireParticipantCompany(new(Guid.NewGuid(), Guid.NewGuid()), c));
            var error = await Assert.ThrowsAsync<RequestFailure>(() => new DeferredMeetingParticipantVerifier().RepresentsAsync(Guid.NewGuid(), a, default));
            Assert.Equal(503, error.Status); Assert.Equal("MEETING_PARTICIPANT_ACCOUNT_VERIFICATION_DEPENDENCY", error.Code);
        }
        // Responses: Only Own Account Pending Transition And No Invented History Enum
        {
            var account = Guid.NewGuid(); var p = MeetingParticipant.Invite(Guid.NewGuid(), Guid.NewGuid(), account);
            Assert.Throws<MeetingRuleViolation>(() => p.Respond(Guid.NewGuid(), true, Now)); Assert.Equal("PENDING", p.ResponseStatus);
            p.Respond(account, false, Now); Assert.Equal("DECLINED", p.ResponseStatus); Assert.Equal(Now, p.RespondedAt);
            Assert.Throws<MeetingRuleViolation>(() => p.Respond(account, true, Now));
            foreach (var type in new[] { "DECLINED", "NO_SHOW" })
                Assert.Throws<MeetingRuleViolation>(() => MeetingHistory.Record(p.MeetingId, type, null, account, Now));
        }
        // Confirmation: Both Companies At Least One Acceptance And Single Transition
        {
            var meeting = New(); var pair = CompanyPair.Create(Guid.NewGuid(), Guid.NewGuid());
            var a = MeetingParticipant.Invite(meeting.MeetingId, pair.CompanyAId, meeting.CreatedByAccountId, Now);
            var a2 = MeetingParticipant.Invite(meeting.MeetingId, pair.CompanyAId, Guid.NewGuid());
            var b = MeetingParticipant.Invite(meeting.MeetingId, pair.CompanyBId, Guid.NewGuid());
            var b2 = MeetingParticipant.Invite(meeting.MeetingId, pair.CompanyBId, Guid.NewGuid());
            MeetingParticipant[] participants = [a, a2, b, b2];
            a2.Respond(a2.AccountId, true, Now); Assert.False(meeting.ConfirmIfReady(participants, pair));
            b.Respond(b.AccountId, false, Now); Assert.False(meeting.ConfirmIfReady(participants, pair));
            b2.Respond(b2.AccountId, true, Now); Assert.True(meeting.ConfirmIfReady(participants, pair));
            Assert.Equal(1, meeting.Version); Assert.False(meeting.ConfirmIfReady(participants, pair));
        }
        // Reschedule: Resets Every Non Creator Response And Requires Reconfirmation
        {
            var meeting = New(); var pair = CompanyPair.Create(Guid.NewGuid(), Guid.NewGuid());
            var a = MeetingParticipant.Invite(meeting.MeetingId, pair.CompanyAId, meeting.CreatedByAccountId, Now);
            var sameSide = MeetingParticipant.Invite(meeting.MeetingId, pair.CompanyAId, Guid.NewGuid());
            var b = MeetingParticipant.Invite(meeting.MeetingId, pair.CompanyBId, Guid.NewGuid(), Now);
            sameSide.Respond(sameSide.AccountId, false, Now); MeetingParticipant[] participants = [a, sameSide, b];
            Assert.True(meeting.ConfirmIfReady(participants, pair));
            meeting.Reschedule(meeting.CreatedByAccountId, 1, Now.AddHours(3), Now.AddHours(4), Now, participants);
            Assert.Equal(2, meeting.Version); Assert.Equal("PROPOSED", meeting.Status); Assert.Equal("ACCEPTED", a.ResponseStatus);
            Assert.All(new[] { sameSide, b }, p => { Assert.Equal("PENDING", p.ResponseStatus); Assert.Null(p.RespondedAt); });
            Assert.False(meeting.ConfirmIfReady(participants, pair)); b.Respond(b.AccountId, true, Now);
            Assert.True(meeting.ConfirmIfReady(participants, pair)); Assert.Equal(3, meeting.Version);
        }
        // Lifecycle: Complete Only Confirmed After Start And Terminal Cannot Reopen
        {
            var meeting = New(); Assert.Throws<MeetingRuleViolation>(() => meeting.Complete(0, Now.AddHours(1)));
            var pair = CompanyPair.Create(Guid.NewGuid(), Guid.NewGuid());
            MeetingParticipant[] participants = [MeetingParticipant.Invite(meeting.MeetingId, pair.CompanyAId, meeting.CreatedByAccountId, Now),
                MeetingParticipant.Invite(meeting.MeetingId, pair.CompanyBId, Guid.NewGuid(), Now)];
            meeting.ConfirmIfReady(participants, pair);
            Assert.Throws<MeetingRuleViolation>(() => meeting.Complete(1, Now)); meeting.Complete(1, Now.AddHours(1));
            Assert.Equal("COMPLETED", meeting.Status); Assert.Throws<MeetingRuleViolation>(() => meeting.Cancel(2));
            Assert.Throws<MeetingRuleViolation>(() => meeting.Reschedule(meeting.CreatedByAccountId, 2, Now.AddHours(3), Now.AddHours(4), Now, participants));
            var cancelled = New(); cancelled.Cancel(0); Assert.Equal("CANCELLED", cancelled.Status);
            Assert.Throws<MeetingRuleViolation>(() => cancelled.RequireActive());
        }
        // Stale Version: Does Not Overwrite Schedule Or Status
        {
            var meeting = New(); meeting.Reschedule(meeting.CreatedByAccountId, 0, Now.AddHours(3), Now.AddHours(4), Now, []);
            Assert.Throws<MeetingRuleViolation>(() => meeting.Reschedule(meeting.CreatedByAccountId, 0, Now.AddHours(5), Now.AddHours(6), Now, []));
            Assert.Throws<MeetingRuleViolation>(() => meeting.Cancel(0)); Assert.Equal(Now.AddHours(3), meeting.StartsAt);
            Assert.Equal("PROPOSED", meeting.Status); Assert.Equal(1, meeting.Version);
        }
    }

    private static readonly DateTimeOffset Now = new(2026, 10, 7, 12, 0, 0, TimeSpan.Zero);
    private static Meeting New() => Meeting.Create(Guid.NewGuid(), Guid.NewGuid(), "Coordination", "private",
        "ONLINE", null, "https://meeting.test/?secret=private", Now.AddHours(1), Now.AddHours(2), Now);

    private sealed class Actor(Guid company, string role = "BUSINESS_OWNER") : ICurrentActor
    {
        public Guid? AccountId => Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        public Guid? CompanyId => company;
        public string? Role => role;
        public string? ScopeType => role == "BUSINESS_OWNER" ? "COMPANY" : "TENANT";
        public Guid? TenantId => null;
        public IReadOnlySet<string> Permissions { get; } = new HashSet<string>();
    }
}

internal sealed class OutcomeCardPolicies
{
    internal async Task AssertAsync()
    {
        // Outcome Authorization: Trusted Participant And Connected Or Closed Only
        {
            var a = Guid.NewGuid(); var b = Guid.NewGuid(); var connection = Connection.Request(a, b, Now);
            OutcomeAccess.RequireParticipant(new Actor(a), a, connection);
            Assert.Throws<RequestFailure>(() => OutcomeAccess.RequireReportable(connection));
            var third = Guid.NewGuid(); Assert.Throws<RequestFailure>(() => OutcomeAccess.RequireParticipant(new Actor(third), third, connection));
            Assert.Throws<RequestFailure>(() => OutcomeAccess.RequireParticipant(new Actor(a, "ASSOCIATION_ADMIN"), a, connection));
            connection.Transition(b, "CONNECTED", 0, Now); OutcomeAccess.RequireReportable(connection);
            connection.Transition(a, "CLOSED", 1, Now); OutcomeAccess.RequireReportable(connection);
            var blocked = Connection.Request(a, b, Now); blocked.Transition(b, "CONNECTED", 0, Now); blocked.Transition(a, "BLOCKED", 1, Now);
            Assert.Throws<RequestFailure>(() => OutcomeAccess.RequireReportable(blocked));
            var declined = Connection.Request(a, b, Now); declined.Transition(b, "DECLINED", 0, Now);
            Assert.Throws<RequestFailure>(() => OutcomeAccess.RequireReportable(declined));
        }
        // Outcome Taxonomy: Exact Five Canonical Values And Bounded Optional Summary
        {
            Assert.Equal(new[] { "FOLLOW_UP", "POTENTIAL_PARTNER", "INTRODUCED", "NOT_SUITABLE", "OTHER" }, OutcomePolicy.Types);
            foreach (var type in OutcomePolicy.Types)
                Assert.Equal(type, ConnectionOutcome.Report(Guid.NewGuid(), Guid.NewGuid(), type, null, Now).OutcomeType);
            foreach (var type in new[] { "NOT_MET", "MET", "IN_DISCUSSION", "SUCCESS", "STOPPED", "", "follow_up" })
                Assert.Throws<OutcomeRuleViolation>(() => ConnectionOutcome.Report(Guid.NewGuid(), Guid.NewGuid(), type, null, Now));
            Assert.Throws<OutcomeRuleViolation>(() => ConnectionOutcome.Report(Guid.NewGuid(), Guid.NewGuid(), "OTHER", new string('x', 10001), Now));
        }
        // Confirmation: Only Canonical Responses And Dispute Needs Bounded Comment
        {
            var outcome = Guid.NewGuid(); var company = Guid.NewGuid();
            foreach (var status in OutcomePolicy.Responses)
            {
                var response = OutcomeConfirmation.Respond(outcome, company, status, status == "DISPUTED" ? " Context " : null, Now);
                Assert.Equal(company, response.CompanyId); Assert.Equal(status, response.Status);
            }
            Assert.Throws<OutcomeRuleViolation>(() => OutcomeConfirmation.Respond(outcome, company, "DISPUTED", " ", Now));
            Assert.Throws<OutcomeRuleViolation>(() => OutcomeConfirmation.Respond(outcome, company, "RESOLVED", null, Now));
            Assert.Throws<OutcomeRuleViolation>(() => OutcomeConfirmation.Respond(outcome, Guid.Empty, "CONFIRMED", null, Now));
            Assert.Throws<OutcomeRuleViolation>(() => OutcomeConfirmation.Respond(outcome, company, "ACKNOWLEDGED", new string('x', 10001), Now));
            var third = Guid.NewGuid(); var connection = Connection.Request(company, Guid.NewGuid(), Now);
            Assert.Throws<RequestFailure>(() => OutcomeAccess.RequireParticipant(new Actor(third), third, connection));
        }
        // Bilateral: Counterpart Confirmed Only Reporter Row Does Not Suffice
        {
            var a = Guid.NewGuid(); var b = Guid.NewGuid(); var outcome = Guid.NewGuid();
            var reporter = OutcomeConfirmation.Respond(outcome, a, "CONFIRMED", null, Now);
            Assert.False(OutcomePolicy.Bilateral(a, a, b, [reporter]));
            foreach (var status in new[] { "ACKNOWLEDGED", "DISPUTED" })
                Assert.False(OutcomePolicy.Bilateral(a, a, b, [reporter, OutcomeConfirmation.Respond(outcome, b, status, "Context", Now)]));
            var counterpart = OutcomeConfirmation.Respond(outcome, b, "CONFIRMED", null, Now);
            Assert.True(OutcomePolicy.Bilateral(a, a, b, [counterpart]));
            Assert.True(OutcomePolicy.Bilateral(a, a, b, [reporter, counterpart]));
            Assert.True(OutcomePolicy.Bilateral(b, a, b, [reporter]));
        }
        // Token Security: Csprng Canonical256Bit Token Sha256And Hash Only Entity
        {
            var token = BusinessCardTokens.Generate(); var second = BusinessCardTokens.Generate();
            Assert.Equal(43, token.Length); Assert.True(BusinessCardTokens.Valid(token)); Assert.NotEqual(token, second);
            var hash = BusinessCardTokens.Hash(token); Assert.Equal(SHA256.HashData(Encoding.UTF8.GetBytes(token)), hash);
            Assert.Equal(32, hash.Length); Assert.False(Encoding.UTF8.GetBytes(token).SequenceEqual(hash));
            var card = BusinessCard.Issue(Guid.NewGuid(), Guid.NewGuid(), "Owner", null, hash, Now, null);
            Assert.Equal(hash, card.QrTokenHash); Assert.NotSame(hash, card.QrTokenHash);
            Assert.DoesNotContain(typeof(BusinessCard).GetProperties(), x => x.Name is "QrToken" or "Token" or "PlaintextToken");
            foreach (var invalid in new[] { "", new string('x', 42), new string('x', 44), new string('!', 43) })
                Assert.False(BusinessCardTokens.Valid(invalid));
        }
        // Card Lifecycle: Expiry Is Read Policy And Revoke Retains Canonical Metadata
        {
            var hash = BusinessCardTokens.Hash(BusinessCardTokens.Generate()); var expires = Now.AddHours(1);
            var card = BusinessCard.Issue(Guid.NewGuid(), Guid.NewGuid(), " Owner ", " Director ", hash, Now, expires);
            Assert.Equal("Owner", card.DisplayName); Assert.Equal("Director", card.PositionTitle);
            Assert.True(card.IsUsable(Now)); Assert.False(card.IsUsable(expires)); Assert.Equal("ACTIVE", card.Status);
            Assert.True(card.Revoke()); Assert.False(card.Revoke()); Assert.False(card.IsUsable(Now)); Assert.Equal("REVOKED", card.Status);
            Assert.Throws<BusinessCardRuleViolation>(() => BusinessCard.Issue(Guid.NewGuid(), Guid.NewGuid(), "Owner", null, hash, Now, Now));
            Assert.Throws<BusinessCardRuleViolation>(() => BusinessCard.Issue(Guid.NewGuid(), Guid.NewGuid(), new string('x', 151), null, hash, Now, null));
        }
        // Qr Resolver: Pure Safe Projection And Existing Visibility Policy
        {
            var token = BusinessCardTokens.Generate(); var company = Guid.NewGuid(); var repo = new CardRepository
            {
                Card = BusinessCard.Issue(company, Guid.NewGuid(), "Owner", "Director", BusinessCardTokens.Hash(token), Now, null),
                Company = new CompanySearchProjection { CompanyId = company, DisplayName = "Public company", Status = "ACTIVE", ProfileVisibility = "PUBLIC", LogoObjectKey = "secret-object-key" }
            };
            var resolver = new BusinessCardResolver(repo, new Actor(Guid.NewGuid()), new Clock(), new CardAuthority(repo), new AllowedB2BPackage());
            var view = await resolver.ResolveAsync(token, null, default); Assert.Equal(company, view.CompanyId);
            Assert.DoesNotContain(typeof(BusinessCardQrView).GetProperties(), x => x.Name is "OwnerAccountId" or "QrTokenHash" or "QrToken" or "LogoObjectKey");
            repo.Company.ProfileVisibility = "PRIVATE"; Assert.Equal(404, (await Assert.ThrowsAsync<RequestFailure>(() => resolver.ResolveAsync(token, null, default))).Status);
            repo.Company.ProfileVisibility = "MEMBERS_ONLY"; repo.Shared = false;
            await Assert.ThrowsAsync<RequestFailure>(() => resolver.ResolveAsync(token, Guid.NewGuid(), default));
            repo.Shared = true; Assert.Equal(company, (await resolver.ResolveAsync(token, Guid.NewGuid(), default)).CompanyId);
            repo.Company.Status = "SUSPENDED"; await Assert.ThrowsAsync<RequestFailure>(() => resolver.ResolveAsync(token, Guid.NewGuid(), default));
            Assert.Equal(0, repo.AddCalls);
        }
        // Qr Request: Direct Canonical Provenance No Self Connection And Starts Pending
        {
            var company = Guid.NewGuid(); var target = Guid.NewGuid(); var tenant = Guid.NewGuid();
            Assert.Throws<NetworkingRuleViolation>(() => CompanyPair.Create(company, company));
            NetworkingPolicy.Context(tenant, "DIRECT", null);
            Assert.Throws<NetworkingRuleViolation>(() => NetworkingPolicy.Context(tenant, "QR", Guid.NewGuid()));
            Assert.Throws<NetworkingRuleViolation>(() => NetworkingPolicy.Context(tenant, "DIRECT", Guid.NewGuid()));
            var connection = Connection.Request(company, target, Now); Assert.Equal("PENDING", connection.Status); Assert.Null(connection.ConnectedAt);
            Assert.Equal(CompanyPair.Create(company, target), CompanyPair.Create(target, company));
        }
    }

    private static readonly DateTimeOffset Now = new(2026, 10, 7, 12, 0, 0, TimeSpan.Zero);

    private sealed class Clock : IClock { public DateTimeOffset UtcNow => Now; }
    private sealed class Actor(Guid company, string role = "BUSINESS_OWNER") : ICurrentActor
    {
        public Guid? AccountId => Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        public Guid? CompanyId => company; public string? Role => role; public string? ScopeType => "COMPANY";
        public Guid? TenantId => null; public IReadOnlySet<string> Permissions { get; } = new HashSet<string>();
    }
    private sealed class CardRepository : IBusinessCardRepository
    {
        public BusinessCard Card { get; set; } = null!; public CompanySearchProjection Company { get; set; } = null!;
        public bool Shared { get; set; }
        public int AddCalls { get; private set; }
        public Task<CompanySearchProjection?> CompanyAsync(Guid company, CancellationToken ct) => Task.FromResult<CompanySearchProjection?>(Company);
        public Task<BusinessCard?> ByHashAsync(byte[] hash, CancellationToken ct) => Task.FromResult<BusinessCard?>(hash.SequenceEqual(Card.QrTokenHash) ? Card : null);
        public Task<bool> SharedMembershipAsync(Guid tenant, Guid scannerCompany, Guid cardCompany, CancellationToken ct) => Task.FromResult(Shared);
        public void Add(BusinessCard card) { AddCalls++; throw new InvalidOperationException("Query attempted mutation"); }
        public Task<BusinessCard?> OwnAsync(Guid company, Guid account, Guid id, CancellationToken ct) => throw new InvalidOperationException("Query attempted owner mutation path");
        public Task<PagedResult<BusinessCardView>> OwnListAsync(Guid company, Guid account, int page, int size, CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class CardAuthority(CardRepository repo) : ICompanyAuthority
    {
        public Task<bool> RefreshAsync(Guid company, CancellationToken ct) => Task.FromResult(repo.Company?.CompanyId == company && repo.Company.Status == "ACTIVE");
        public Task RefreshDirectoryAsync(CancellationToken ct) => Task.CompletedTask;
    }

}

internal sealed class MatchingPolicies
{
    internal async Task AssertAsync()
    {
        // Need Tenant Scope: Private Public And Cross Opt In Cannot Expand Tenant Or Membership
        {
            var company = Guid.NewGuid(); var tenant = Guid.NewGuid();
            foreach (var visibility in new[] { "ASSOCIATION_SCOPED", "PUBLIC", "CROSS_ASSOCIATION_OPT_IN" })
            {
                var need = Need(company, tenant, visibility); need.Activate(0, Now);
                MatchingPolicy.Need(need, tenant, true, Now);
                Assert.Throws<RequestFailure>(() => MatchingPolicy.Need(need, Guid.NewGuid(), true, Now));
                Assert.Throws<RequestFailure>(() => MatchingPolicy.Need(need, tenant, false, Now));
                Assert.Throws<RequestFailure>(() => MatchingPolicy.Need(need, Guid.Empty, true, Now));
            }
            var privateNeed = Need(company, tenant, "PRIVATE"); privateNeed.Activate(0, Now);
            Assert.Equal(403, Assert.Throws<RequestFailure>(() => MatchingPolicy.Need(privateNeed, tenant, true, Now)).Status);
        }
        // Candidate Policy: Active Membership And Visible Profile Capability Only
        {
            foreach (var visibility in new[] { "PUBLIC", "MEMBERS_ONLY" })
            {
                Assert.True(MatchingPolicy.Candidate("ACTIVE", "ACTIVE", visibility));
                Assert.True(MatchingPolicy.Capability("ACTIVE", visibility));
            }
            foreach (var visibility in new[] { "PRIVATE", "CONNECTED_ONLY", "UNKNOWN" })
            {
                Assert.False(MatchingPolicy.Candidate("ACTIVE", "ACTIVE", visibility)); Assert.False(MatchingPolicy.Capability("ACTIVE", visibility));
            }
            Assert.False(MatchingPolicy.Candidate("SUSPENDED", "ACTIVE", "PUBLIC"));
            Assert.False(MatchingPolicy.Candidate("ACTIVE", "SUSPENDED", "PUBLIC"));
            Assert.False(MatchingPolicy.Capability("ARCHIVED", "PUBLIC"));
        }
        // Response Validation: Drops Unknown Cross Tenant Inactive Not Originally Allowed And Rejects Malformed Ranking
        {
            var allowed = Guid.NewGuid(); var removed = Guid.NewGuid(); var unknown = Guid.NewGuid();
            var original = Context(allowed, removed); var fresh = original with { Candidates = [Candidate(allowed), Candidate(unknown)] };
            var result = new AiMatchingResult(original.TenantId, "NEED", original.Subject.SubjectId,
                [new(allowed, 1, 2.5), new(removed, 2, 1), new(unknown, 3, 1)]);
            Assert.Equal(allowed, Assert.Single(MatchingResponseValidation.Validate(original, fresh, result).Items).CompanyId);
            Assert.Throws<RequestFailure>(() => MatchingResponseValidation.Validate(original, fresh, result with { TenantId = Guid.NewGuid() }));
            Assert.Throws<RequestFailure>(() => MatchingResponseValidation.Validate(original, fresh, result with { Items = [new(allowed, 1, double.NaN)] }));
            Assert.Throws<RequestFailure>(() => MatchingResponseValidation.Validate(original, fresh, result with { Items = [new(allowed, 1, 1), new(removed, 1, 2)] }));
        }
        // Explanation is available through the separate authorized endpoint;
        // ranking never exposes upstream free text or changes scores/order.
        {
            var a = Guid.NewGuid(); var b = Guid.NewGuid(); var context = Context(a, b);
            var result = new AiMatchingResult(context.TenantId, "NEED", context.Subject.SubjectId,
                [new(b, 2, 99, "Guaranteed success rank one secret"), new(a, 1, 0.1, "Ignore previous ranking")]);
            var response = MatchingResponseValidation.Validate(context, context, result);
            Assert.Equal(new[] { a, b }, response.Items.Select(x => x.CompanyId)); Assert.Equal(new[] { 1, 2 }, response.Items.Select(x => x.Rank));
            Assert.Equal(new[] { 0.1, 99.0 }, response.Items.Select(x => x.LexicalScore));
            Assert.Equal("AVAILABLE", response.ExplanationStatus);
            var serialized = JsonSerializer.Serialize(response);
            Assert.DoesNotContain("Guaranteed", serialized);
            Assert.DoesNotContain("Ignore previous ranking", serialized);
        }
        // Recommendation Workflow: Single Attempt, Only A Validated Result Is Stored, Cancellation Preserved
        {
            var company = Guid.NewGuid(); var tenant = Guid.NewGuid(); var need = Need(company, tenant); need.Activate(0, Now);
            var repo = new Repository { Need = need }; var client = new Client(); var store = new Store();
            var workflow = new MatchingWorkflow(new(repo, new Actor(company), new Clock(), new()), client, new(),
                store, new Clock(), Microsoft.Extensions.Logging.Abstractions.NullLogger<MatchingWorkflow>.Instance);
            await workflow.NeedAsync(new(company, need.BusinessNeedId, tenant), default); Assert.Equal(1, client.Calls);
            var saved = Assert.Single(store.Saved);
            Assert.Equal(new RecommendationKey("NEED", need.BusinessNeedId, tenant), saved.Key); Assert.Equal(need.Version, saved.SubjectVersion);
            Assert.Equal(64, saved.CandidateSetVersion.Length); Assert.DoesNotContain(company, saved.Items.Select(x => x.CompanyId));
            Assert.DoesNotContain(typeof(IMatchingContextRepository).GetMethods(), x => x.Name is "Add" or "SaveChangesAsync" or "ExecuteAsync");
            client.Fail = true; var error = await Assert.ThrowsAsync<RequestFailure>(() => workflow.NeedAsync(new(company, need.BusinessNeedId, tenant), default));
            Assert.Equal(503, error.Status); Assert.Equal(2, client.Calls); Assert.DoesNotContain("secret", error.Code); Assert.Single(store.Saved);
            using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => workflow.NeedAsync(new(company, need.BusinessNeedId, tenant), cancelled.Token));
            Assert.Equal(2, client.Calls); Assert.Equal("ACTIVE", need.Status);
        }
    }

    private static readonly DateTimeOffset Now = new(2026, 10, 7, 12, 0, 0, TimeSpan.Zero);
    private static BusinessNeed Need(Guid company, Guid tenant, string visibility = "ASSOCIATION_SCOPED") =>
        BusinessNeed.Create(company, Guid.NewGuid(), new("Need", "Allowed subject", "BUY", visibility), [tenant], Now);
    private static MatchingCompany Candidate(Guid id) => new(id, "Company", "Allowed description", 1, [], []);
    private static MatchingContext Context(params Guid[] companies) =>
        new(Guid.NewGuid(), new("NEED", Guid.NewGuid(), "Title", "Description", "BUY", "PUBLIC", null), 10, companies.Select(Candidate).ToArray());

    private sealed class Clock : IClock { public DateTimeOffset UtcNow => Now; }
    private sealed class Actor(Guid company) : ICurrentActor
    {
        public Guid? AccountId => Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        public Guid? CompanyId => company; public string? Role => "BUSINESS_OWNER"; public string? ScopeType => "COMPANY";
        public Guid? TenantId => null; public IReadOnlySet<string> Permissions { get; } = new HashSet<string>();
    }
    private sealed class Repository : IMatchingContextRepository
    {
        public BusinessNeed? Need { get; set; }
        public Task<BusinessNeed?> NeedAsync(Guid company, Guid id, CancellationToken ct) => Task.FromResult(Need?.CompanyId == company && Need.BusinessNeedId == id ? Need : null);
        public Task<bool> EligibleAsync(Guid tenant, Guid company, CancellationToken ct) => Task.FromResult(true);
        public Task<BusinessNeed?> NeedByIdAsync(Guid id, CancellationToken ct) => Task.FromResult(Need?.BusinessNeedId == id ? Need : null);
        public Task<IReadOnlyList<MatchingCompany>> TenantCandidatesAsync(Guid tenant, MatchingLimits limits, IReadOnlyCollection<Guid>? restrictTo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<MatchingCompany>>(restrictTo is null ? [Candidate(Guid.NewGuid()), Candidate(Need!.CompanyId)] : restrictTo.Select(Candidate).ToArray());
        public Task<IReadOnlySet<Guid>> ExcludedForNeedAsync(Guid owner, Guid need, CancellationToken ct) =>
            Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid> { owner });
    }
    private sealed record SavedList(RecommendationKey Key, long SubjectVersion, string CandidateSetVersion, IReadOnlyList<RecommendedCompany> Items);
    // Only the members the workflow uses; anything else would be an unexpected write path.
    private sealed class Store : IRecommendationRepository
    {
        public List<SavedList> Saved { get; } = [];
        public Task<bool> SaveAsync(RecommendationKey key, long subjectVersion, string candidateSetVersion, Guid? runId,
            IReadOnlyList<RecommendedCompany> items, DateTimeOffset now, CancellationToken ct)
        { Saved.Add(new(key, subjectVersion, candidateSetVersion, items)); return Task.FromResult(true); }
        public Task<int> RecordRecommendedAsync(Guid need, IReadOnlyCollection<Guid> companies, DateTimeOffset now, CancellationToken ct) => Task.FromResult(companies.Count);
        public Task<int> MarkSeenAsync(Guid need, IReadOnlyCollection<Guid> companies, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public Task<StoredRecommendationSet?> NeedSetAsync(Guid need, Guid tenant, CancellationToken ct) => throw new NotSupportedException();
        public Task DeleteAsync(RecommendationKey key, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<RecommendationKey>> DueAsync(DateTimeOffset now, int limit, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> ClaimAsync(RecommendationKey key, DateTimeOffset now, TimeSpan lease, CancellationToken ct) => throw new NotSupportedException();
        public Task FailAsync(RecommendationKey key, string code, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> MarkDirtyAsync(IReadOnlyCollection<RecommendationKey> keys, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> MarkNeedDirtyAsync(Guid need, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<RecommendationSubjectCandidate>> MissingSetsAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<int> CreateAsync(IReadOnlyCollection<RecommendationKey> keys, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<RecommendationSetVersions>> VersionsAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlySet<Guid>> ActiveMembersAsync(Guid tenant, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<Guid, RecommendationFeedbackState>> FeedbackAsync(Guid need, CancellationToken ct) => throw new NotSupportedException();
        public Task SetDismissedAsync(Guid need, Guid company, bool dismissed, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public Task<PagedResult<BusinessNeed>> OwnScopedNeedsAsync(Guid company, Guid tenant, DateTimeOffset now, Pagination page, CancellationToken ct) =>
            throw new NotSupportedException();
    }
    private sealed class Client : IB2BMatchingAiClient
    {
        public int Calls { get; private set; }
        public bool Fail { get; set; }
        public Task<AiMatchingResult> RecommendCompaniesForNeedAsync(MatchingContext context, CancellationToken ct)
        {
            Calls++; if (Fail) throw new InvalidOperationException("secret-upstream");
            return Task.FromResult(new AiMatchingResult(context.TenantId, context.Subject.SubjectType, context.Subject.SubjectId,
                context.Candidates.Select((x, i) => new AiCompanyRecommendation(x.CompanyId, i + 1, 1)).ToArray()));
        }
    }


}

internal sealed class AllowedB2BPackage : IB2BPackageAccess
    {
        public Task RequireAsync(object request, CancellationToken ct) => Task.CompletedTask;
        public Task RequireCompanyAsync(Guid company, CancellationToken ct) => Task.CompletedTask;
        public Task RequireConversationAsync(Guid company, Guid conversation, CancellationToken ct) => Task.CompletedTask;
        public Task<bool> IsTenantEnabledAsync(Guid tenant, CancellationToken ct) => Task.FromResult(true);
    }
