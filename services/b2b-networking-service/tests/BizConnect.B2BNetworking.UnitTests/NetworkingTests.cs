using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Networking;
using BizConnect.B2BNetworking.Domain;
using Xunit;
namespace BizConnect.B2BNetworking.UnitTests;

public sealed class NetworkingTests
{
    [Fact]
    public async Task Connection_Pair_Lifecycle_And_ContextPolicies_AreEnforced()
    {
        // Pair: Normalizes Both Directions And Rejects Self Empty
        {
            var a = Guid.Parse("00000001-0000-0000-0000-000000000000"); var b = Guid.Parse("00000002-0000-0000-0000-000000000000");
            Assert.Equal(CompanyPair.Create(a, b), CompanyPair.Create(b, a));
            Assert.Equal(a, CompanyPair.Create(b, a).CompanyAId);
            Assert.Throws<NetworkingRuleViolation>(() => CompanyPair.Create(a, a));
            Assert.Throws<NetworkingRuleViolation>(() => CompanyPair.Create(a, Guid.Empty));
        }
        // Introduction Authorization: Production Catalog And Feature Fail Closed
        {
            var tenant = Guid.NewGuid(); var actor = new Actor { TenantId = tenant };
            var access = new AssociationIntroductionAccess(actor);
            Assert.Equal(403, Assert.Throws<RequestFailure>(() => access.RequireManager(tenant)).Status);
            ((HashSet<string>)actor.Permissions).Add("B2B_INTRODUCTION_MANAGE");
            Assert.Equal(actor.AccountId, access.RequireManager(tenant));
            Assert.Equal(403, Assert.Throws<RequestFailure>(() => access.RequireManager(Guid.NewGuid())).Status);
            actor.Role = "BUSINESS_OWNER";
            Assert.Equal(403, Assert.Throws<RequestFailure>(() => access.RequireManager(tenant)).Status);
            var error = await Assert.ThrowsAsync<RequestFailure>(() => new DeferredMemberReferralFeatureGate().RequireEnabledAsync(tenant, Guid.NewGuid(), default));
            Assert.Equal(503, error.Status);
            Assert.Equal(503, (await Assert.ThrowsAsync<RequestFailure>(() => new DeferredEventConnectionVerifier().VerifyAsync(
                Guid.NewGuid(), tenant, Guid.NewGuid(), Guid.NewGuid(), default))).Status);
        }
        // Introduction: Only Recipient Responds And System Does Not Send
        {
            var from = Guid.NewGuid(); var to = Guid.NewGuid();
            var introduction = BusinessIntroduction.Send("ASSOCIATION", Guid.NewGuid(), from, to, null, null, "  Public message ", Now);
            Assert.Equal("SENT", introduction.Status); Assert.Equal("Public message", introduction.Message);
            Assert.Throws<NetworkingRuleViolation>(() => introduction.Respond(from, true));
            introduction.Respond(to, true); Assert.Equal("ACCEPTED", introduction.Status);
            Assert.True(Assert.Throws<NetworkingRuleViolation>(() => introduction.Respond(to, false)).Conflict);
            var declined = BusinessIntroduction.Send("BUSINESS", from, from, to, null, null, null, Now);
            declined.Respond(to, false); Assert.Equal("DECLINED", declined.Status);
            Assert.Throws<NetworkingRuleViolation>(() => BusinessIntroduction.Send("SYSTEM_SUGGESTION", from, from, to, null, null, null, Now));
        }
        // Context Shape: Only Canonical Sources And Correct Reference Shape
        {
            var tenant = Guid.NewGuid();
            NetworkingPolicy.Context(tenant, "DIRECT", null);
            foreach (var source in NetworkingPolicy.SourceTypes.Where(x => x != "DIRECT"))
            {
                NetworkingPolicy.Context(tenant, source, Guid.NewGuid());
                Assert.Throws<NetworkingRuleViolation>(() => NetworkingPolicy.Context(tenant, source, null));
            }
            foreach (var source in new[] { "AI", "QR", "BUSINESS_CARD", "UNKNOWN" })
                Assert.Throws<NetworkingRuleViolation>(() => NetworkingPolicy.Context(tenant, source, Guid.NewGuid()));
            Assert.Throws<NetworkingRuleViolation>(() => NetworkingPolicy.Context(tenant, "DIRECT", Guid.NewGuid()));
            Assert.Throws<NetworkingRuleViolation>(() => NetworkingPolicy.Context(Guid.Empty, "DIRECT", null));
        }
        // Lifecycle: Connect Close And Decline Or Block Remain Terminal
        {
            var a = Guid.NewGuid(); var b = Guid.NewGuid(); var c = Connection.Request(a, b, Now);
            Assert.Equal(0, c.Version); c.Transition(b, "CONNECTED", 0, Now.AddMinutes(1));
            Assert.Equal(Now.AddMinutes(1), c.ConnectedAt); c.Transition(a, "CLOSED", 1, Now.AddMinutes(2));
            Assert.Equal(2, c.Version); Assert.Equal(Now.AddMinutes(2), c.ClosedAt);
            Assert.Throws<NetworkingRuleViolation>(c.RequireReusable);
            var declined = Connection.Request(a, b, Now); declined.Transition(b, "DECLINED", 0, Now);
            Assert.Throws<NetworkingRuleViolation>(declined.RequireReusable);
            foreach (var connected in new[] { false, true })
            {
                var blocked = Connection.Request(a, b, Now);
                if (connected) blocked.Transition(b, "CONNECTED", 0, Now);
                blocked.Transition(a, "BLOCKED", blocked.Version, Now);
                Assert.Throws<NetworkingRuleViolation>(blocked.RequireReusable);
                Assert.Throws<NetworkingRuleViolation>(() => blocked.Transition(b, "CONNECTED", blocked.Version, Now));
            }
        }
        // Participant: Requester Cannot Accept And Other Company Cannot Mutate
        {
            var a = Guid.NewGuid(); var b = Guid.NewGuid(); var c = Connection.Request(a, b, Now);
            Assert.Throws<NetworkingRuleViolation>(() => c.Transition(a, "CONNECTED", 0, Now));
            Assert.Throws<NetworkingRuleViolation>(() => c.Transition(a, "DECLINED", 0, Now));
            Assert.Throws<NetworkingRuleViolation>(() => c.Transition(Guid.NewGuid(), "BLOCKED", 0, Now));
            Assert.Equal("PENDING", c.Status); Assert.Equal(0, c.Version);
        }
        // Stale Version: Cannot Mutate State And History Keeps Sanitized Reason
        {
            var a = Guid.NewGuid(); var b = Guid.NewGuid(); var c = Connection.Request(a, b, Now);
            c.Transition(b, "CONNECTED", 0, Now);
            Assert.True(Assert.Throws<NetworkingRuleViolation>(() => c.Transition(a, "CLOSED", 0, Now)).Conflict);
            Assert.Equal("CONNECTED", c.Status); Assert.Equal(1, c.Version);
            var history = ConnectionHistory.Create(c.ConnectionId, null, "PENDING", Guid.NewGuid(), " Request reason ", Now);
            Assert.Null(history.FromStatus); Assert.Equal("Request reason", history.Reason);
            Assert.Throws<NetworkingRuleViolation>(() => NetworkingPolicy.OptionalText(new string('x', 4001)));
            Assert.Throws<NetworkingRuleViolation>(() => NetworkingPolicy.OptionalText("text\0hidden"));
        }
        // Reusable Connected Pair: New Context Does Not Reset State Or Version
        {
            var a = Guid.NewGuid(); var b = Guid.NewGuid(); var c = Connection.Request(a, b, Now);
            c.Transition(b, "CONNECTED", 0, Now); c.RequireReusable();
            var tenant = Guid.NewGuid();
            var direct = ConnectionContext.Create(c.ConnectionId, tenant, "DIRECT", null, Now);
            var need = ConnectionContext.Create(c.ConnectionId, tenant, "BUSINESS_NEED", Guid.NewGuid(), Now);
            Assert.Equal(direct.ConnectionId, need.ConnectionId); Assert.NotEqual(direct.SourceType, need.SourceType);
            Assert.Equal("CONNECTED", c.Status); Assert.Equal(1, c.Version); Assert.Equal(a, c.RequestedByCompanyId);
        }
    }

    private static readonly DateTimeOffset Now = new(2026, 10, 7, 12, 0, 0, TimeSpan.Zero);

    private sealed class Actor : ICurrentActor
    {
        public Guid? AccountId { get; } = Guid.NewGuid();
        public string? Role { get; set; } = "ASSOCIATION_ADMIN";
        public string? ScopeType => "TENANT";
        public Guid? TenantId { get; set; }
        public Guid? CompanyId => null;
        public IReadOnlySet<string> Permissions { get; } = new HashSet<string>();
    }
}
