using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEventRegistrations;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Queries.GetEventRegistrations;

public sealed class GetEventRegistrationsQueryHandlerTests
{
    private readonly EventStore store = new();
    private readonly EventBoundary boundary = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public GetEventRegistrationsQueryHandlerTests() { requests.Returns(false); requests.Returns(boundary.Participant); }

    [Fact]
    public async Task UnknownStatusFilterIsRejected()
    {
        var e = store.SeedEvent(EventStatus.OPEN);
        store.Registrations.Add(TestData.Registration(e));

        await Assert.ThrowsAsync<ArgumentException>(() => new GetEventRegistrationsQueryHandler(new ParticipantDirectory(), store, store, access).Handle(new(TestData.Tenant, e.EventId, new(), "UNKNOWN"), default));
    }
}
