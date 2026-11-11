using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetCommittedRegistration;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Queries;

// FN-048-01 View and register for events
public sealed class GetCommittedRegistrationTests
{
    private readonly EventStore store = new();
    private readonly EventBoundary boundary = new();
    private readonly TestRequests requests = new();
    public GetCommittedRegistrationTests() { requests.Returns(false); requests.Returns(boundary.Participant); }

    [Fact, UnitCase("FN-048-01", "UTCID03", "N", Pre = "Paid registration; invoice linked after the response was built", Input = "Read the committed registration",
        Return = "Response carries the committed invoice id", Exception = "None")]
    public async Task FN048_01_UTCID03_ReturnsCommittedInvoiceState()
    {
        var e = store.SeedEvent(EventStatus.OPEN, true);
        var r = store.SeedRegistration(e);
        var before = EventRegistrationDto.From(r);
        r.BillingInvoiceId = Guid.NewGuid();

        var result = await new GetCommittedRegistrationQueryHandler(store).Handle(new(TestData.Tenant, before), default);

        Assert.Equal(r.BillingInvoiceId, result.BillingInvoiceId);
        Assert.Null(before.BillingInvoiceId);
    }
}
