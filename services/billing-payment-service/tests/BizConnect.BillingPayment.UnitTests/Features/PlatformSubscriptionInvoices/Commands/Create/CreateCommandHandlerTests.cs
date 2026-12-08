using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.EventFeeInvoices.Commands.CreateEventFeeInvoice;
using BizConnect.BillingPayment.Application.Features.EventFeeInvoices;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using MembershipInvoice = BizConnect.BillingPayment.Application.Features.MembershipFeeInvoices.Commands.Create;
using PlatformInvoice = BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Commands.Create;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PlatformSubscriptionInvoices.Commands.Create;

public sealed class CreateCommandHandlerTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Ledger _ledger = new();
    private readonly FixedClock _clock = new();

    private Task<MembershipFeeInvoiceOutcome> Create(PlatformSubscriptionInvoiceRequestV1 request) =>
        new PlatformInvoice.CreateCommandHandler(_ledger, _ledger, Services.Platform(_tenant), _clock).Handle(new PlatformInvoice.CreateCommand(request), default);

    [Fact]
    public async Task IssuesSubscriptionInvoiceToPlatform()
    {
        var outcome = await Create(new(Guid.NewGuid(), _tenant, Guid.NewGuid(), 2000000m, "YEARLY", "RENEW", TestData.T0.AddDays(7), "Gói Chuyên nghiệp"));

        Assert.True(outcome.Created);
        Assert.Equal((PayeeType.PLATFORM, (Guid?)null, _tenant, InvoiceStatus.ISSUED), (outcome.Invoice.PayeeType, outcome.Invoice.PayeeId, outcome.Invoice.PayerId, outcome.Invoice.Status));
        Assert.Contains("gia hạn", outcome.Invoice.Description);
    }

    [Fact]
    public async Task RetryReturnsTheSameInvoice()
    {
        var request = new PlatformSubscriptionInvoiceRequestV1(Guid.NewGuid(), _tenant, Guid.NewGuid(), 2000000m, "MONTHLY", "INITIAL", TestData.T0.AddDays(7));
        var first = await Create(request);

        var again = await Create(request);

        Assert.False(again.Created);
        Assert.Equal(first.Invoice.InvoiceId, again.Invoice.InvoiceId);
    }

    [Fact]
    public Task ZeroAmountIsRejected() =>
        Assert.ThrowsAsync<BillingException>(() => Create(new(Guid.NewGuid(), _tenant, Guid.NewGuid(), 0m, "MONTHLY", "INITIAL", TestData.T0.AddDays(7))));
}
