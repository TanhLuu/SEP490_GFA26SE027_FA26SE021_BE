using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetCommittedRegistration;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Queries.GetCommittedRegistration;

public sealed class GetCommittedRegistrationQueryHandlerTests
{
    private readonly EventStore store = new();
    private readonly EventBoundary boundary = new();
    private readonly TestRequests requests = new();
    public GetCommittedRegistrationQueryHandlerTests() { requests.Returns(false); requests.Returns(boundary.Participant); }

    [Fact]
    public async Task ReturnsCommittedInvoiceState()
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
