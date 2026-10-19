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
        new("Conference", Now.AddDays(1), Now.AddDays(1).AddHours(2), visibility, paid, capacity, VenueName: "Test venue");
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

    private sealed class Boundary : IEventParticipantBoundary
    {
        public Task<EventParticipantContext> ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct) =>
            Task.FromResult(new EventParticipantContext(tenantId, accountId, companyId, true, null, false));
    }
}
