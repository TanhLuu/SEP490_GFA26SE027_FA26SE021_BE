using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.FinanceWorkspace;
using BizConnect.BillingPayment.Application.Features.FinanceWorkspace.Queries.FinanceWorkspaceDetail;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.FinanceWorkspace.Queries.FinanceWorkspaceDetail;

public sealed class FinanceWorkspaceDetailQueryHandlerTests
{
    private readonly FinanceStore _store = new();

    private Guid Stored(Invoice invoice)
    {
        _store.Details[invoice.InvoiceId] = new(new(InvoiceUseCaseRules.View(invoice), []), true);
        return invoice.InvoiceId;
    }

    private Task<FinanceInvoiceDetail> Read(Guid id, BillingIdentity? who = null) =>
        new FinanceWorkspaceDetailQueryHandler(Who.Actor(who ?? Who.SuperAdmin()), _store).Handle(new(id), default);

    [Fact]
    public async Task SuperAdminSeesPlatformInvoice()
    {
        var id = Stored(Make.Platform(Guid.NewGuid()));

        var detail = await Read(id);

        Assert.Equal(id, detail.Invoice.Invoice.InvoiceId);
        Assert.True(detail.CanCancel);
    }

    [Fact]
    public Task MembershipInvoiceIsNotInWorkspace() =>
        Expect.Failure(() => Read(Stored(Make.Membership(Guid.NewGuid(), Guid.NewGuid()))), "INVOICE_NOT_FOUND");
}
