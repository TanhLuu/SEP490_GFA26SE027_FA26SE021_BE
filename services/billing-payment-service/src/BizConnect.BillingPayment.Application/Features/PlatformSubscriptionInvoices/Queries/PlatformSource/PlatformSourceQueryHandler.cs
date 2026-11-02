using BizConnect.BillingPayment.Application.Features.Invoices;
using MediatR;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using static BizConnect.BillingPayment.Application.Features.Invoices.InvoiceUseCaseRules;

namespace BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Queries.PlatformSource;
public sealed class PlatformSourceQueryHandler(MediatR.IMediator mediator, IInvoiceSourceStore storeInvoiceSourceStore, IBillingServiceActor serviceActor) : IRequestHandler<PlatformSourceQuery, InvoiceDetail>
{
    public async Task<InvoiceDetail> Handle(PlatformSourceQuery command, CancellationToken ct)
    {
        var source = command.Source;
        var tenant = command.Tenant;
        serviceActor.PlatformCaller(tenant, "billing.platform-subscription.read");
        Require(source != Guid.Empty, 400, "INVALID_SOURCE_ID");
        var rows = await storeInvoiceSourceStore.BySourceAsync(InvoiceSourceType.PLATFORM_SUBSCRIPTION, source, tenant, ct);
        Require(rows.Count <= 1, 409, "INVOICE_SOURCE_INVARIANT_VIOLATION");
        return await mediator.Send(new BizConnect.BillingPayment.Application.Features.Invoices.Queries.LoadInvoiceDetail.InvoiceDetailQuery(rows.SingleOrDefault() ?? throw new BillingException(404, "INVOICE_NOT_FOUND")), ct);
    }
}
