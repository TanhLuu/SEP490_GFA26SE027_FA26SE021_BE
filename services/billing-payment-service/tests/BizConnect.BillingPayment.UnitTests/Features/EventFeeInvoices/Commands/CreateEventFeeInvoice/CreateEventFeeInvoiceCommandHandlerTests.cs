using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.EventFeeInvoices.Commands.CreateEventFeeInvoice;
using BizConnect.BillingPayment.Application.Features.EventFeeInvoices;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using MembershipInvoice = BizConnect.BillingPayment.Application.Features.MembershipFeeInvoices.Commands.Create;
using PlatformInvoice = BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Commands.Create;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.EventFeeInvoices.Commands.CreateEventFeeInvoice;

public sealed class CreateEventFeeInvoiceCommandHandlerTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Guid _company = Guid.NewGuid();
    private readonly Ledger _ledger = new();
    private readonly FixedClock _clock = new();

    private Task<MembershipFeeInvoiceOutcome> Create(EventFeeInvoiceRequestV1 request, BillingServiceActor? caller = null) =>
        new CreateEventFeeInvoiceCommandHandler(_ledger, _ledger, caller ?? Services.Events(_tenant), _clock).Handle(new CreateEventFeeInvoiceCommand(request), default);

    private EventFeeInvoiceRequestV1 Registration(decimal amount = 300000m) =>
        new(_tenant, Guid.NewGuid(), Guid.NewGuid(), _company, TestData.T0.AddDays(1), amount, "Hội thảo xuất khẩu");

    [Fact]
    public async Task IssuesInvoiceForPaidRegistration()
    {
        var outcome = await Create(Registration());

        Assert.True(outcome.Created);
        Assert.Equal((InvoiceStatus.ISSUED, InvoiceSourceType.EVENT_FEE, 300000m), (outcome.Invoice.Status, outcome.Invoice.SourceType, outcome.Invoice.TotalAmount));
        Assert.Single(_ledger.Events);
    }

    [Fact]
    public async Task RetryReturnsTheSameInvoice()
    {
        var request = Registration();
        var first = await Create(request);

        var again = await Create(request);

        Assert.False(again.Created);
        Assert.Equal(first.Invoice.InvoiceId, again.Invoice.InvoiceId);
        Assert.Single(_ledger.Invoices);
    }

    [Fact]
    public Task UnauthorizedCallerIsRejected() =>
        Assert.ThrowsAsync<BillingException>(() => Create(Registration(), Services.Events(Guid.NewGuid())));
}
