using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.CreateEvent;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands;

// FN-047-01 Create and update event
public sealed class CreateEventTests
{
    private readonly EventStore store = new();
    private readonly EventBoundary boundary = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new();
    private readonly TestRequests requests = new();
    public CreateEventTests() { requests.Returns(false); requests.Returns(boundary.Participant); }

    private Task<EventDto> Create(CreateEventCommand request, CancellationToken ct = default) =>
        new CreateEventCommandHandler(store, store, boundary, access, actor, clock).Handle(request, ct);

    [Fact, UnitCase("FN-047-01", "UTCID04", "N", Pre = "Valid stored state", Input = "CreateEvent: creates Within Monthly Limit",
        Return = "Creates Within Monthly Limit", Exception = "None")]
    public async Task FN047_01_UTCID04_CreatesWithinMonthlyLimit()
    {
        var result = await Create(new(TestData.Tenant, TestData.EventConfig()));

        Assert.Equal(EventStatus.DRAFT, result.Status);
        Assert.Single(store.Events);
        Assert.Equal(1, store.TenantLocks);
        Assert.Equal(1, store.Flushes);
    }

    [Fact, UnitCase("FN-047-01", "UTCID05", "B", Pre = "Valid stored state", Input = "CreateEvent: rejects At Quota Boundary",
        Return = "No result; mutation is rejected", Exception = "EventQuotaExceededException")]
    public async Task FN047_01_UTCID05_RejectsAtQuotaBoundary()
    {
        boundary.Limit = 0;

        await Assert.ThrowsAsync<EventQuotaExceededException>(() => Create(new(TestData.Tenant, TestData.EventConfig())));
        Assert.Empty(store.Events);
        Assert.Equal(0, store.Flushes);
    }
}
