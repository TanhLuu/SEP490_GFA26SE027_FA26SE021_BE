using BizConnect.BillingPayment.Application.Features.Invoices;
using MediatR;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using static BizConnect.BillingPayment.Application.Features.Invoices.InvoiceUseCaseRules;

namespace BizConnect.BillingPayment.Application.Features.MembershipFeeInvoices.Queries.BySource;
public sealed class BySourceQueryHandler(MediatR.IMediator mediator, IInvoiceSourceStore storeInvoiceSourceStore, IBillingServiceActor serviceActor) : IRequestHandler<BySourceQuery, InvoiceDetail>
{
    public async Task<InvoiceDetail> Handle(BySourceQuery command, CancellationToken ct)
    {
        var source = command.Source;
        var tenant = command.Tenant;
        serviceActor.MembershipCaller(tenant, "billing.membership-fee.read");
        BillingActor.Require(source != Guid.Empty, 400, "INVALID_SOURCE_ID");
        var rows = await storeInvoiceSourceStore.BySourceAsync(InvoiceSourceType.MEMBERSHIP_FEE, source, tenant, ct);
        BillingActor.Require(rows.Count <= 1, 409, "INVOICE_SOURCE_INVARIANT_VIOLATION");
        var invoice = rows.SingleOrDefault() ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
        return await mediator.Send(new BizConnect.BillingPayment.Application.Features.Invoices.Queries.LoadInvoiceDetail.InvoiceDetailQuery(invoice), ct);
    }
}
