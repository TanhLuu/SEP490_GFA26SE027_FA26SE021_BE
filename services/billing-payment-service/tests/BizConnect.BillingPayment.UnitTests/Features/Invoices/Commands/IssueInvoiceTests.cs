using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Features.Invoices.Commands.Issue;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Invoices.Commands;

public sealed class IssueInvoiceTests
{
    private readonly PaymentWorld world = new();

    [Fact, UnitCase("FN-052-04", "UTCID11", "N", Pre = "AA owns a draft invoice with one price snapshot", Input = "Issue invoice", Return = "ISSUED with the same description and subtotal")]
    public async Task FN052_04_UTCID11_IssuesDraftSnapshot()
    {
        var invoice = world.MemberInvoice(status: InvoiceStatus.DRAFT);
        var who = Who.Association(world.Tenant);
        var result = await new IssueCommandHandler(world.Cancellation(who), world.Ledger, Who.Actor(who), world.Clock)
            .Handle(new(world.Tenant, invoice.InvoiceId, InvoiceStatus.ISSUED, new InvoiceAction { Version = invoice.Version }), default);
        Assert.Equal(InvoiceStatus.ISSUED, result.Status);
        Assert.Equal(invoice.Description, result.Description);
        Assert.Equal(500000m, result.Subtotal);
    }

    [Fact, UnitCase("FN-052-04", "UTCID12", "A", Pre = "AA owns draft invoice with missing description", Input = "Issue invoice", Return = "Draft retained", Exception = "INVALID_INVOICE_DESCRIPTION")]
    public async Task FN052_04_UTCID12_RejectsInvalidSnapshot()
    {
        var invoice = world.MemberInvoice(status: InvoiceStatus.DRAFT);
        invoice.Description = "";
        var who = Who.Association(world.Tenant);
        await Expect.Failure(() => new IssueCommandHandler(world.Cancellation(who), world.Ledger, Who.Actor(who), world.Clock)
            .Handle(new(world.Tenant, invoice.InvoiceId, InvoiceStatus.ISSUED, new InvoiceAction { Version = invoice.Version }), default), "INVALID_INVOICE_DESCRIPTION");
        Assert.Equal(InvoiceStatus.DRAFT, invoice.Status);
        Assert.Empty(world.Ledger.History);
    }
}
