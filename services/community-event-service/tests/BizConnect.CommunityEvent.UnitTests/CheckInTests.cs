using System.Security.Claims;
using BizConnect.CommunityEvent.Application.CheckIn;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Domain.CheckIn;
using BizConnect.CommunityEvent.Domain.Events;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

public sealed class CheckInTests
{
    private static readonly DateTimeOffset Start = new(2026, 10, 7, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid Tenant = Guid.NewGuid(), Account = Guid.NewGuid(), Company = Guid.NewGuid();
    private static (Event Event, EventRegistration Registration) Fixture(bool paid = false, int occupied = 0)
    {
        var e = Event.Create(Tenant, Account, new("Event", Start, Start.AddHours(2), "PUBLIC", paid, 1), Start.AddHours(-1));
        e.Transition("publish", Start.AddHours(-1)); e.Transition("open", Start.AddHours(-1));
        return (e, EventRegistration.Create(e, Account, Company, null, occupied, Start.AddHours(-1)));
    }
    [Fact]
    public void TokenLifecyclePreservesHistoryAndHonorsInclusiveExpiry()
    {
        var t = CheckInToken.Issue(Guid.NewGuid(), CheckInSecrets.Generate().Hash, Start, Start.AddHours(1));
        Assert.True(t.IsValid(Start)); Assert.True(t.IsValid(Start.AddHours(1))); Assert.False(t.IsValid(Start.AddHours(1).AddTicks(1)));
        Assert.False(t.IsValid(Start.AddTicks(-1))); t.Revoke(Start.AddMinutes(1)); t.Revoke(Start.AddMinutes(2));
        Assert.False(t.IsValid(Start.AddMinutes(3))); Assert.Equal(Start.AddMinutes(1), t.RevokedAt);
    }
    [Fact]
    public void TokenSecurityUsesRandomBytesAndOnlyHashCanBePersisted()
    {
        var a = CheckInSecrets.Generate(); var b = CheckInSecrets.Generate(); Assert.NotEqual(a.Token, b.Token);
        Assert.Equal(32, a.Hash.Length); Assert.Equal(a.Hash, CheckInSecrets.Hash(a.Token));
        Assert.Equal(a.Hash, CheckInSecrets.Hash(a.Token.ToLowerInvariant()));
        Assert.Equal(new[] { "CheckInTokenId", "ExpiresAt", "IssuedAt", "RegistrationId", "RevokedAt", "TokenHash" }, typeof(CheckInToken).GetProperties().Select(p => p.Name).Order());
        Assert.DoesNotContain(typeof(Attendance).GetProperties(), p => p.Name.Contains("Token"));
    }
    [Fact]
    public void OnlyConfirmedRegistrationOnLiveEventCanCheckIn()
    {
        var valid = Fixture(); Assert.True(CheckInPolicy.Accepts(valid.Event, valid.Registration, Start));
        foreach (var f in new[] { Fixture(true), Fixture(false, 1) }) Assert.False(CheckInPolicy.Accepts(f.Event, f.Registration, Start));
        valid.Registration.Cancel(valid.Event, Start.AddMinutes(-1)); Assert.False(CheckInPolicy.Accepts(valid.Event, valid.Registration, Start));
        var cancelled = Fixture(); cancelled.Event.Transition("cancel", Start); Assert.False(CheckInPolicy.Accepts(cancelled.Event, cancelled.Registration, Start));
    }
    [Fact]
    public void QrFormatAndLifetimeValidationNeverReflectSecretInErrors()
    {
        foreach (var bad in new[] { "private-secret", "ceci1." + new string('Z', 64), "business." + new string('A', 64), new string('a', 1000) })
        {
            var ex = Assert.Throws<ArgumentException>(() => CheckInSecrets.Hash(bad)); Assert.DoesNotContain(bad, ex.Message);
        }
        var secret = CheckInSecrets.Generate(); var token = CheckInToken.Issue(Guid.NewGuid(), secret.Hash, Start, null);
        Assert.True(token.IsValid(Start)); token.Revoke(Start); Assert.False(token.IsValid(Start));
        // Unknown token is a lookup denial, exercised with the relational repository.
    }
    [Fact]
    public void AttendanceMethodsKeepOnlyManualStaffIdentityAndRespectRelation()
    {
        var f = Fixture(); var other = Fixture();
        foreach (var method in new[] { "QR", "OFFLINE_SYNC" })
        {
            var a = Attendance.Create(f.Event, f.Registration, Start, method); Assert.Null(a.CheckedInByAccountId);
            Assert.Throws<ArgumentException>(() => Attendance.Create(f.Event, f.Registration, Start, method, Account));
        }
        Assert.Equal(Account, Attendance.Create(f.Event, f.Registration, Start, "MANUAL", Account).CheckedInByAccountId);
        Assert.Throws<EventStateException>(() => Attendance.Create(other.Event, f.Registration, Start, "QR"));
        // Duplicate prevention belongs to the shared relational unique guard, not an in-memory entity check.
    }
    [Fact]
    public void StaffAuthorizationRequiresTenantPermissionAndOwnershipIsNotTokenPossession()
    {
        CheckInAccess Access(string role, string scope = "TENANT", bool permission = true, Guid? tenant = null, Guid? account = null)
        {
            var claims = new List<Claim> { new("sub", (account ?? Account).ToString()), new("company_id", Company.ToString()), new("tenant_id", (tenant ?? Tenant).ToString()), new("role", role), new("scope_type", scope) };
            if (permission) claims.Add(new("permission", CommunityPermissions.EVENT_CHECKIN));
            var actor = new ClaimsCurrentActor(new ClaimsPrincipal(new ClaimsIdentity(claims, "test")));
            return new(actor, new CommunityAccessAuthorizer(actor));
        }
        Access("ASSOCIATION_ADMIN").Staff(Tenant); Access("CUSTOM").Staff(Tenant);
        foreach (var denied in new[] { Access("BUSINESS_OWNER"), Access("CUSTOM", "UNIT"), Access("CUSTOM", permission: false), Access("ASSOCIATION_ADMIN", tenant: Guid.NewGuid()) }) Assert.Throws<ForbiddenException>(() => denied.Staff(Tenant));
        var participant = Access("BUSINESS_OWNER", account: Guid.NewGuid()); participant.Participant(Tenant);
        Assert.Throws<ForbiddenException>(() => participant.Own(Fixture().Registration));
    }
    [Fact]
    public void OfflineRetryComparesSemanticPayloadAndKeepsPersistedResult()
    {
        var f = Fixture();
        foreach (var result in new[] { "ACCEPTED", "DUPLICATE", "REJECTED" })
        {
            var op = OfflineCheckInOperation.Create(Guid.NewGuid(), f.Event.EventId, f.Registration.RegistrationId, "device", Start, Start.AddMinutes(1), result);
            Assert.True(op.Matches(f.Event.EventId, f.Registration.RegistrationId, "device", Start.ToOffset(TimeSpan.FromHours(7))));
            Assert.False(op.Matches(f.Event.EventId, f.Registration.RegistrationId, "other", Start));
            Assert.False(op.Matches(Guid.NewGuid(), f.Registration.RegistrationId, "device", Start));
            Assert.Equal(result, op.Result);
        }
    }
    [Fact]
    public void EventWindowAndOfflineClientTimestampHaveNoInventedGraceOrLateSync()
    {
        var f = Fixture(); Assert.True(CheckInPolicy.InWindow(f.Event, Start)); Assert.True(CheckInPolicy.InWindow(f.Event, f.Event.EndsAt));
        Assert.False(CheckInPolicy.InWindow(f.Event, Start.AddTicks(-1))); Assert.False(CheckInPolicy.InWindow(f.Event, f.Event.EndsAt.AddTicks(1)));
        var at = Start.AddMinutes(1); Assert.Equal(at, Attendance.Create(f.Event, f.Registration, at, "OFFLINE_SYNC").CheckedInAt);
        f.Event.Transition("close", Start); f.Event.Transition("complete", f.Event.EndsAt);
        Assert.False(CheckInPolicy.Accepts(f.Event, f.Registration, at));
    }
}
