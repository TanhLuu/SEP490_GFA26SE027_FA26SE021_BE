using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Invoices.Commands.Issue;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Invoices.Commands.Issue;

public sealed class IssueCommandHandlerTests
{
    private readonly PaymentWorld world = new();

    [Fact]
    public async Task IssuesDraftSnapshot()
    {
        var invoice = world.MemberInvoice(status: InvoiceStatus.DRAFT);
        var who = Who.Association(world.Tenant);
        var result = await new IssueCommandHandler(world.Cancellation(who), world.Ledger, Who.Actor(who), world.Clock)
            .Handle(new(world.Tenant, invoice.InvoiceId, InvoiceStatus.ISSUED, new InvoiceAction { Version = invoice.Version }), default);
        Assert.Equal(InvoiceStatus.ISSUED, result.Status);
        Assert.Equal(invoice.Description, result.Description);
        Assert.Equal(500000m, result.Subtotal);
    }

    [Fact]
    public Task OtherAssociationCannotIssue()
    {
        var invoice = world.MemberInvoice(status: InvoiceStatus.DRAFT);
        var who = Who.Association(Guid.NewGuid());
        return Assert.ThrowsAsync<BillingException>(() => new IssueCommandHandler(world.Cancellation(who), world.Ledger, Who.Actor(who), world.Clock)
            .Handle(new(world.Tenant, invoice.InvoiceId, InvoiceStatus.ISSUED, new InvoiceAction { Version = invoice.Version }), default));
    }

    [Fact]
    public Task StaleVersionCannotIssue()
    {
        var invoice = world.MemberInvoice(status: InvoiceStatus.DRAFT);
        var who = Who.Association(world.Tenant);
        return Assert.ThrowsAsync<BillingException>(() => new IssueCommandHandler(world.Cancellation(who), world.Ledger, Who.Actor(who), world.Clock)
            .Handle(new(world.Tenant, invoice.InvoiceId, InvoiceStatus.ISSUED, new InvoiceAction { Version = invoice.Version + 1 }), default));
    }
}
