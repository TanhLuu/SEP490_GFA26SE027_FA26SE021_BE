using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEventRegistrations;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Queries;

// FN-048-03 Manage registrants and waitlist
public sealed class GetEventRegistrationsTests
{
    private readonly EventStore store = new();
    private readonly EventBoundary boundary = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public GetEventRegistrationsTests() { requests.Returns(false); requests.Returns(boundary.Participant); }

    [Fact, UnitCase("FN-048-03", "UTCID03", "N", Pre = "Valid stored state", Input = "GetEventRegistrations: enriches Participant Names",
        Return = "Enriches Participant Names", Exception = "None")]
    public async Task FN048_03_UTCID03_EnrichesParticipantNames()
    {
        var e = store.SeedEvent(EventStatus.OPEN);
        store.Registrations.Add(TestData.Registration(e));

        var result = await new GetEventRegistrationsQueryHandler(new ParticipantDirectory(), store, store, access).Handle(new(TestData.Tenant, e.EventId, new(), null), default);
        var row = Assert.Single(result.Items);

        Assert.Equal("Business", row.CompanyName);
        Assert.Equal("Owner", row.AccountName);
    }

    [Fact, UnitCase("FN-048-03", "UTCID07", "A", Pre = "Open event with one registration", Input = "GetEventRegistrations with status filter UNKNOWN",
        Return = "No page returned", Exception = "ArgumentException")]
    public async Task FN048_03_UTCID07_UnknownStatusFilterIsRejected()
    {
        var e = store.SeedEvent(EventStatus.OPEN);
        store.Registrations.Add(TestData.Registration(e));

        await Assert.ThrowsAsync<ArgumentException>(() => new GetEventRegistrationsQueryHandler(new ParticipantDirectory(), store, store, access).Handle(new(TestData.Tenant, e.EventId, new(), "UNKNOWN"), default));
    }
}
