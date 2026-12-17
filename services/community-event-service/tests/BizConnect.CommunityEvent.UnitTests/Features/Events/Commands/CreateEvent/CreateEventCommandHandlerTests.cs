using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.CreateEvent;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands.CreateEvent;

public sealed class CreateEventCommandHandlerTests
{
    private readonly EventStore store = new();
    private readonly EventBoundary boundary = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new();
    private readonly TestRequests requests = new();
    public CreateEventCommandHandlerTests() { requests.Returns(false); requests.Returns(boundary.Participant); }

    private Task<EventDto> Create(CreateEventCommand request, CancellationToken ct = default) =>
        new CreateEventCommandHandler(store, store, boundary, access, actor, clock).Handle(request, ct);

    [Fact]
    public async Task RejectsAtQuotaBoundary()
    {
        boundary.Limit = 0;

        await Assert.ThrowsAsync<EventQuotaExceededException>(() => Create(new(TestData.Tenant, TestData.EventConfig())));
        Assert.Empty(store.Events);
        Assert.Equal(0, store.Flushes);
    }

    [Fact]
    public async Task CreatesDraftWithinQuota()
    {
        var result = await Create(new(TestData.Tenant, TestData.EventConfig()));

        Assert.Equal(EventStatus.DRAFT, result.Status);
        Assert.Single(store.Events);
        Assert.Equal(1, store.Flushes);
    }

    [Fact]
    public async Task OnlineDraftRetainsItsFormatWithoutLink()
    {
        var draft = TestData.EventConfig() with { EventFormat = EventFormat.ONLINE, VenueName = null, AddressText = null };
        var result = await Create(new(TestData.Tenant, draft));
        Assert.Equal(EventFormat.ONLINE, result.EventFormat);
        Assert.Null(result.OnlineUrl);
    }

    [Theory]
    [InlineData(EventFormat.OFFLINE, null, "https://meet.example.org")]
    [InlineData(EventFormat.ONLINE, "Hall", "https://meet.example.org")]
    [InlineData(EventFormat.ONLINE, null, "http://meet.example.org")]
    [InlineData(EventFormat.ONLINE, null, "https://user:password@meet.example.org")]
    public async Task RejectsIncompatibleLocationsOrUnsafeLinks(EventFormat format, string? venue, string url)
    {
        var input = TestData.EventConfig() with { EventFormat = format, VenueName = venue, AddressText = null, OnlineUrl = url };
        await Assert.ThrowsAsync<Domain.Exceptions.InputValidationException>(() => Create(new(TestData.Tenant, input)));
        Assert.Empty(store.Events);
    }
}
