using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Features.Invoices.Commands.Issue;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Invoices.Commands.Issue;

/// <summary>
/// Only the Association Admin of the receiving association issues its own draft, at the version it last read.
/// Platform subscription invoices are never issued by an association.
/// </summary>
[Trait("Scope", "Core")]
public sealed class IssueCommandHandlerTests
{
    private readonly PaymentWorld _w = new();

    // The controller always sends ISSUED as the target of this command.
    private Task<InvoiceResultV1> Issue(Invoice invoice, BillingIdentity who, long? version = 2) =>
        new IssueCommandHandler(_w.Cancellation(who), _w.Ledger, Who.Actor(who), _w.Clock)
            .Handle(new IssueCommand(_w.Tenant, invoice.InvoiceId, InvoiceStatus.ISSUED, new InvoiceAction { Version = version }), default);

    private void NothingWritten(Invoice invoice, InvoiceStatus status)
    {
        Assert.Equal(status, invoice.Status);
        Assert.Empty(_w.Ledger.History);
        Assert.Empty(_w.Ledger.Events);
        Assert.Equal(0, _w.Ledger.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task IssuesDraftMembershipInvoiceAndAnnouncesIt()
    {
        var invoice = _w.MemberInvoice(status: InvoiceStatus.DRAFT);

        var result = await Issue(invoice, Who.Association(_w.Tenant));

        Assert.Equal((InvoiceStatus.ISSUED, 500000m), (result.Status, result.TotalAmount));
        var history = Assert.Single(_w.Ledger.History);
        Assert.Equal((InvoiceStatus.DRAFT, InvoiceStatus.ISSUED, ActorType.ACCOUNT), (history.FromStatus, history.ToStatus, history.ChangedByType));
        // A membership fee also tells Company Membership that the fee is now payable.
        Assert.Equal([InvoiceEvents.StatusChanged, InvoiceEvents.MembershipIssued], _w.Ledger.Events.Select(e => e.EventType));
        Assert.Equal(1, _w.Ledger.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task AdminOfAnotherAssociationCannotIssue()
    {
        var invoice = _w.MemberInvoice(status: InvoiceStatus.DRAFT);

        await Expect.Failure(() => Issue(invoice, Who.Association(Guid.NewGuid())), "TENANT_ADMINISTRATION_FORBIDDEN");

        NothingWritten(invoice, InvoiceStatus.DRAFT);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task IssuedInvoiceCannotBeIssuedAgain()
    {
        var invoice = _w.MemberInvoice();

        var error = await Expect.Failure(() => Issue(invoice, Who.Association(_w.Tenant)), "INVALID_INVOICE_TRANSITION");

        Assert.Equal(409, error.Status);
        NothingWritten(invoice, InvoiceStatus.ISSUED);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task StaleVersionIsRejected()
    {
        var invoice = _w.MemberInvoice(status: InvoiceStatus.DRAFT);

        await Expect.Failure(() => Issue(invoice, Who.Association(_w.Tenant), version: 1), "INVOICE_VERSION_CONFLICT");

        NothingWritten(invoice, InvoiceStatus.DRAFT);
    }
}
