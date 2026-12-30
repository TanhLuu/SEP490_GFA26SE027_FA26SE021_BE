using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.CreateEvent;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands.CreateEvent;

/// <summary>Event drafts must meet schedule, format and quota requirements.</summary>
[Trait("Scope", "Core")]
public sealed class CreateEventCommandHandlerTests
{
    private readonly EventStore store = new();
    private readonly EventBoundary boundary = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new();

    private Task<EventDto> Create(CreateEventCommand request, CancellationToken ct = default) =>
        new CreateEventCommandHandler(store, store, boundary, access, actor, clock).Handle(request, ct);

    [Trait("Type", "A")]
    [Fact]
    public async Task RejectsAtQuotaBoundary()
    {
        boundary.Limit = 0;

        await Assert.ThrowsAsync<EventQuotaExceededException>(() => Create(new(TestData.Tenant, TestData.EventConfig())));
        Assert.Empty(store.Events);
        Assert.Equal(0, store.Flushes);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task CreatesDraftWithinQuota()
    {
        var result = await Create(new(TestData.Tenant, TestData.EventConfig()));

        Assert.Equal(EventStatus.DRAFT, result.Status);
        Assert.Single(store.Events);
        Assert.Equal(1, store.Flushes);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task OnlineDraftRetainsItsFormatWithoutLink()
    {
        var draft = TestData.EventConfig() with { EventFormat = EventFormat.ONLINE, VenueName = null, AddressText = null };
        var result = await Create(new(TestData.Tenant, draft));
        Assert.Equal(EventFormat.ONLINE, result.EventFormat);
        Assert.Null(result.OnlineUrl);
    }

    [Trait("Type", "A")]
    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    public async Task RejectsAnEventWithoutSeats(int? capacity)
    {
        var error = await Assert.ThrowsAsync<InputValidationException>(() =>
            Create(new(TestData.Tenant, TestData.EventConfig() with { Capacity = capacity })));

        Assert.Equal("EVENT_CAPACITY_INVALID", error.Code);
        Assert.Empty(store.Events);
    }
}
