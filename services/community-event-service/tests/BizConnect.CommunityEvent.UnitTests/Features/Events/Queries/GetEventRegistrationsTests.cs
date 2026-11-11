using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEventRegistrations;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Queries;

// FN-048-03 Manage the registrant list
public sealed class GetEventRegistrationsTests
{
    private readonly EventStore store = new();
    private readonly EventBoundary boundary = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public GetEventRegistrationsTests() { requests.Returns(false); requests.Returns(boundary.Participant); }

    [Fact, UnitCase("FN-048-03", "UTCID02", "A", Pre = "Open event with one registration", Input = "GetEventRegistrations with status filter UNKNOWN",
        Return = "No page returned", Exception = "ArgumentException")]
    public async Task FN048_03_UTCID02_UnknownStatusFilterIsRejected()
    {
        var e = store.SeedEvent(EventStatus.OPEN);
        store.Registrations.Add(TestData.Registration(e));

        await Assert.ThrowsAsync<ArgumentException>(() => new GetEventRegistrationsQueryHandler(new ParticipantDirectory(), store, store, access).Handle(new(TestData.Tenant, e.EventId, new(), "UNKNOWN"), default));
    }
}
