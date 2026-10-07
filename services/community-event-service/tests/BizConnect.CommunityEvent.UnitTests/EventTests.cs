using System.Security.Claims;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Domain.Events;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

public sealed class EventTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 6, 8, 0, 0, TimeSpan.Zero);
    private static readonly Guid Tenant = Guid.NewGuid(), Account = Guid.NewGuid(), Company = Guid.NewGuid(), Membership = Guid.NewGuid();
    private static EventConfiguration Config(bool paid = false, int? capacity = null, string visibility = "PUBLIC") =>
        new("Conference", Now.AddDays(1), Now.AddDays(1).AddHours(2), visibility, paid, capacity);
    private static Event Draft(EventConfiguration? c = null) => Event.Create(Tenant, Account, c ?? Config(), Now);
    private static Event Open(EventConfiguration? c = null)
    {
        var e = Draft(c); e.Transition("publish", Now); e.Transition("open", Now); return e;
    }

    [Fact]
    public void LifecycleIsExplicitAndCompletedOrCancelledAreTerminal()
    {
        var e = Draft(); Assert.Throws<EventStateException>(() => e.Transition("open", Now));
        e.Transition("publish", Now); Assert.Equal("PUBLISHED", e.Status);
        Assert.Throws<EventStateException>(() => e.EnsureRegistrationOpen(Now));
        e.Transition("open", Now); e.EnsureRegistrationOpen(Now);
        e.Transition("close", Now);
        Assert.Throws<EventStateException>(() => e.Transition("complete", Now));
        e.Transition("complete", e.EndsAt); Assert.Equal("COMPLETED", e.Status);
        foreach (var op in new[] { "open", "cancel", "publish", "complete" }) Assert.Throws<EventStateException>(() => e.Transition(op, e.EndsAt));
        foreach (var stages in new[] { 0, 1, 2, 3 })
        {
            var cancelled = Draft();
            foreach (var op in new[] { "publish", "open", "close" }.Take(stages)) cancelled.Transition(op, Now);
            cancelled.Transition("cancel", Now);
            Assert.Throws<EventStateException>(() => cancelled.Transition("open", Now));
        }
        Assert.Throws<EventStateException>(() => Open().Update(Config(), Now));
    }

    [Fact]
    public void TimeCapacityAndLocationValidationCoverInvalidConfigurationAndWindowEdges()
    {
        var c = Config();
        foreach (var invalid in new[] { c with { EndsAt = c.StartsAt }, c with { Capacity = 0 }, c with { Capacity = -1 },
            c with { RegistrationClosesAt = c.StartsAt.AddMinutes(1) },
            c with { RegistrationOpensAt = Now, RegistrationClosesAt = Now }, c with { OnlineUrl = "javascript:alert(1)" } })
            Assert.Throws<ArgumentException>(() => Draft(invalid));
        var e = Open(c with { VenueName = "Hall", AddressText = "City", OnlineUrl = "https://example.test/meeting", RegistrationOpensAt = Now, RegistrationClosesAt = Now.AddHours(1) });
        e.EnsureRegistrationOpen(Now);
        Assert.Throws<EventStateException>(() => e.EnsureRegistrationOpen(Now.AddTicks(-1)));
        Assert.Throws<EventStateException>(() => e.EnsureRegistrationOpen(Now.AddHours(1)));
        Assert.Throws<EventStateException>(() => Open().EnsureRegistrationOpen(c.StartsAt));
        Assert.Null(Draft().Capacity);
    }

    [Fact]
    public void ScheduleStaysWithinEventAndInvalidReplacementLeavesAggregateIntact()
    {
        var c = Config(); var valid = new EventScheduleInput("Session", c.StartsAt, c.EndsAt);
        var e = Draft(c with { Schedule = [valid] });
        foreach (var item in new[] { valid with { StartsAt = c.StartsAt.AddTicks(-1) }, valid with { EndsAt = c.EndsAt.AddTicks(1) }, valid with { EndsAt = c.StartsAt } })
        {
            Assert.Throws<ArgumentException>(() => e.Update(c with { Schedule = [item] }, Now));
            Assert.Single(e.Schedule); Assert.Equal("Session", e.Schedule.Single().Title);
        }
        e.Update(c with { Schedule = [] }, Now); Assert.Empty(e.Schedule);
        e.Transition("publish", Now);
        Assert.Throws<EventStateException>(() => e.Update(c with { Schedule = [valid] }, Now));
    }

    [Fact]
    public void PublicMembersOnlyAndTargetedUseExplicitEligibilityRules()
    {
        var publicContext = new EventParticipantContext(Tenant, Account, Company, true, null, false);
        EventAccess.EnsureEligible(Draft(), publicContext);
        var members = Draft(Config(visibility: "MEMBERS_ONLY"));
        Assert.Throws<ForbiddenException>(() => EventAccess.EnsureEligible(members, publicContext));
        EventAccess.EnsureEligible(members, publicContext with { MembershipId = Membership, MembershipActive = true });
        Assert.Throws<ForbiddenException>(() => EventAccess.EnsureEligible(Draft(), publicContext with { CompanyUsable = false }));
        var targeted = Draft(Config(visibility: "TARGETED"));
        Assert.Throws<EventStateException>(() => targeted.Transition("publish", Now));
        Assert.Throws<ForbiddenException>(() => EventAccess.EnsureEligible(targeted, publicContext));
    }

    [Fact]
    public void FreePaidAndFullRegistrationStatesRespectSeatReservation()
    {
        foreach (var paid in new[] { false, true })
        {
            var e = Open(Config(paid, 1));
            var r = EventRegistration.Create(e, Account, Company, Membership, 0, Now);
            Assert.Equal(paid ? "PENDING_PAYMENT" : "CONFIRMED", r.Status); Assert.Null(r.BillingInvoiceId); Assert.Null(r.MembershipId);
            Assert.Equal("WAITLISTED", EventRegistration.Create(e, Guid.NewGuid(), Company, null, 1, Now).Status);
            Assert.Equal(paid ? "PENDING_PAYMENT" : "CONFIRMED", EventRegistration.Create(Open(Config(paid)), Account, Company, null, 1000, Now).Status);
        }
    }

    [Fact]
    public void CancellationRetainsIdentityAndIsTerminalWithVersionGuard()
    {
        foreach (var pair in new[] { (false, 0), (true, 0), (true, 1) })
        {
            var e = Open(Config(pair.Item1, 1)); var r = EventRegistration.Create(e, Account, Company, null, pair.Item2, Now);
            var id = r.RegistrationId;
            r.Cancel(e, Now.AddMinutes(1));
            Assert.Equal("CANCELLED", r.Status); Assert.Equal(id, r.RegistrationId); Assert.Equal(Account, r.AccountId);
            Assert.Equal(Now.AddMinutes(1), r.CancelledAt);
            Assert.Throws<EventStateException>(() => r.Cancel(e, Now));
            Assert.Throws<EventStateException>(() => r.CheckVersion(-1));
        }
        var late = Open(); var registration = EventRegistration.Create(late, Account, Company, null, 0, Now);
        Assert.Throws<EventStateException>(() => registration.Cancel(late, late.StartsAt));
        // Duplicate EventId/AccountId is checked with the relational unique guard in integration tests.
    }

    [Fact]
    public async Task AuthorizationRequiresTenantPermissionAndTrustedCompanyContext()
    {
        EventAccess Access(string role, string scope = "TENANT", bool permissions = true, Guid? tenant = null)
        {
            var claims = new List<Claim> { new("sub", Account.ToString()), new("company_id", Company.ToString()),
                new("tenant_id", (tenant ?? Tenant).ToString()), new("role", role), new("scope_type", scope) };
            if (permissions) claims.AddRange([new("permission", CommunityPermissions.EVENT_MANAGE), new("permission", CommunityPermissions.EVENT_REGISTER)]);
            var actor = new ClaimsCurrentActor(new ClaimsPrincipal(new ClaimsIdentity(claims, "test")));
            return new(actor, new CommunityAccessAuthorizer(actor), new Boundary());
        }
        Access("ASSOCIATION_ADMIN", permissions: false).Manage(Tenant); Access("CUSTOM").Manage(Tenant);
        foreach (var denied in new[] { Access("BUSINESS_OWNER"), Access("CUSTOM", "UNIT"), Access("CUSTOM", permissions: false), Access("ASSOCIATION_ADMIN", tenant: Guid.NewGuid()) })
            Assert.Throws<ForbiddenException>(() => denied.Manage(Tenant));
        Assert.Equal(Company, (await Access("BUSINESS_OWNER", permissions: false).ResolveAsync(Tenant, default)).CompanyId);
        await Assert.ThrowsAsync<ForbiddenException>(() => Access("ASSOCIATION_ADMIN", permissions: false).ResolveAsync(Tenant, default));
        await Assert.ThrowsAsync<ExternalDependencyUnavailableException>(() => new UnavailableEventBoundary().ResolveAsync(Tenant, Account, Company, default));
    }

    [Fact]
    public void InvoiceCreationIsNotPaymentAndBillingRequestUsesStableBusinessReference()
    {
        var e = Open(Config(true, 1)); var r = EventRegistration.Create(e, Account, Company, null, 0, Now); var invoice = Guid.NewGuid();
        Assert.Throws<EventStateException>(() => r.ConfirmVerifiedPayment(e, invoice, 1));
        r.RecordInvoice(invoice); Assert.Equal("PENDING_PAYMENT", r.Status);
        r.RecordInvoice(invoice); Assert.Equal("PENDING_PAYMENT", r.Status);
        Assert.Throws<EventStateException>(() => r.ConfirmVerifiedPayment(e, Guid.NewGuid(), 1));
        Assert.Throws<EventStateException>(() => r.ConfirmVerifiedPayment(e, invoice, 2));
        r.ConfirmVerifiedPayment(e, invoice, 1); r.ConfirmVerifiedPayment(e, invoice, 1); Assert.Equal("CONFIRMED", r.Status);
        var message = EventFeeMessages.Request(e, r); using var json = JsonDocument.Parse(message.Payload);
        Assert.Equal(r.RegistrationId, json.RootElement.GetProperty("IdempotencyKey").GetGuid());
        Assert.DoesNotContain(json.RootElement.EnumerateObject(), p => p.Name is "Amount" or "Currency" or "PaymentStatus");
        Assert.Equal("PENDING", message.Status);
        Assert.DoesNotContain(typeof(EventConfiguration).GetProperties(), p => p.Name is "PaymentStatus" or "Paid" or "BillingInvoiceId");
    }
    private sealed class Boundary : IEventParticipantBoundary
    {
        public Task<EventParticipantContext> ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct) =>
            Task.FromResult(new EventParticipantContext(tenantId, accountId, companyId, true, null, false));
    }
}
