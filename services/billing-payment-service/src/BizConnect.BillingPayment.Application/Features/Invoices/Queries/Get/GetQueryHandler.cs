using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Features.Invoices;
using MediatR;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using static BizConnect.BillingPayment.Application.Features.Invoices.InvoiceUseCaseRules;

namespace BizConnect.BillingPayment.Application.Features.Invoices.Queries.Get;
public sealed class GetQueryHandler(InvoiceDetailActions details, IInvoiceStore storeInvoiceStore, IBillingActor actor) : IRequestHandler<GetQuery, InvoiceDetail>
{
    public async Task<InvoiceDetail> Handle(GetQuery command, CancellationToken ct)
    {
        var id = command.Id;
        var tenant = command.Tenant;
        var scope = ReadScope(tenant);
        var invoice = await storeInvoiceStore.ByIdAsync(id, scope, ct) ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
        if (PlatformInvoiceScope.IsSuperAdmin(actor.Identity) && !PlatformInvoiceScope.Visible(invoice))
            throw new BillingException(404, "INVOICE_NOT_FOUND");
        return await details.DetailAsync(invoice, ct);
    }

    private Guid? ReadScope(Guid? requested)
    {
        Require(requested is null || requested != Guid.Empty, 400, "INVALID_TENANT_ID");
        var identity = actor.Identity;
        Require(identity is not null, 401, "UNAUTHENTICATED");
        if (identity!.RoleKind == "SYSTEM" && identity.RoleCode == "SUPER_ADMIN" && identity.ScopeType == "PLATFORM")
            return requested;
        Require(identity.RoleKind == "SYSTEM" && identity.RoleCode == "ASSOCIATION_ADMIN" && identity.ScopeType == "TENANT" && identity.ScopeId is not null && identity.ScopeId != Guid.Empty && (requested is null || requested == identity.ScopeId), 403, "INVOICE_READ_FORBIDDEN");
        return identity.ScopeId;
    }
}
