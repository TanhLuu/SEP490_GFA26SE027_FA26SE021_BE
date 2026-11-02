using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.FinancialLifecycle;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using MediatR;
using static BizConnect.BillingPayment.Application.Features.Payments.PaymentProviderRules;

namespace BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentEnsureReceipt;
public sealed class PaymentEnsureReceiptCommandHandler(IPaymentSettlementStore storePaymentSettlementStore, TimeProvider clock) : IRequestHandler<PaymentEnsureReceiptCommand, MediatR.Unit>
{
    private DateTimeOffset Now => InvoiceRules.Utc(clock.GetUtcNow());

    public async Task<MediatR.Unit> Handle(PaymentEnsureReceiptCommand command, CancellationToken ct)
    {
        var invoice = command.invoice;
        var intent = command.intent;
        var payment = command.payment;
        if (await storePaymentSettlementStore.ReceiptByTransactionAsync(payment.PaymentTransactionId, ct)is not null)
            return MediatR.Unit.Value;
        storePaymentSettlementStore.AddReceipt(BizConnect.BillingPayment.Application.Features.FinancialLifecycle.FinancialRules.AutomaticReceipt(invoice, payment, intent.InvoiceId, Now));
        return MediatR.Unit.Value;
    }
}
