using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.FinancialLifecycle;
using BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.PaymentAttempts;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.FinancialLifecycle.Queries.PaymentAttempts;

public sealed class PaymentAttemptsQueryHandlerTests
{
    private readonly PaymentWorld _w = new();

    private Task<IReadOnlyList<PaymentAttemptView>> Read(Guid invoice, BillingIdentity who) =>
        new PaymentAttemptsQueryHandler(_w.Ledger, _w.Ledger, Who.Actor(who)).Handle(new(invoice), default);

    private Guid InvoiceWithOneAttempt()
    {
        var invoice = _w.MemberInvoice();
        _w.Ledger.Attempts[invoice.InvoiceId] = [new(Guid.NewGuid(), invoice.TotalAmount, PaymentIntentStatus.PENDING, PaymentProvider.PAYOS, "123456", TestData.T0, TestData.T0, null)];
        return invoice.InvoiceId;
    }

    [Fact]
    public async Task PayerSeesAttempts() => Assert.Single(await Read(InvoiceWithOneAttempt(), Who.Owner(_w.Company)));

    [Fact]
    public async Task ReceivingAssociationSeesAttempts() => Assert.Single(await Read(InvoiceWithOneAttempt(), Who.Association(_w.Tenant)));
}
