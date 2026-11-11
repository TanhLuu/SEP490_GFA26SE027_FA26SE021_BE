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

    [Fact, UnitCase("FN-053-01", "UTCID01", "N", Pre = "AA owns a draft invoice with one price snapshot", Input = "Issue invoice", Return = "ISSUED with the same description and subtotal")]
    public async Task FN053_01_UTCID01_IssuesDraftSnapshot()
    {
        var invoice = world.MemberInvoice(status: InvoiceStatus.DRAFT);
        var who = Who.Association(world.Tenant);
        var result = await new IssueCommandHandler(world.Cancellation(who), world.Ledger, Who.Actor(who), world.Clock)
            .Handle(new(world.Tenant, invoice.InvoiceId, InvoiceStatus.ISSUED, new InvoiceAction { Version = invoice.Version }), default);
        Assert.Equal(InvoiceStatus.ISSUED, result.Status);
        Assert.Equal(invoice.Description, result.Description);
        Assert.Equal(500000m, result.Subtotal);
    }

}
