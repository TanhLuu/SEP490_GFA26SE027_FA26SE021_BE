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
        var scope = ReadScope(tenant, out var staff);
        var invoice = await storeInvoiceStore.ByIdAsync(id, scope, ct) ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
        if (staff && invoice.PayerType != PayerType.COMPANY)
            throw new BillingException(404, "INVOICE_NOT_FOUND");
        if (PlatformInvoiceScope.IsSuperAdmin(actor.Identity) && !PlatformInvoiceScope.Visible(invoice))
            throw new BillingException(404, "INVOICE_NOT_FOUND");
        return await details.DetailAsync(invoice, ct);
    }

    /// <summary>Super Admin reads any association; Association Admin and invoice-reading staff read their own.</summary>
    private Guid? ReadScope(Guid? requested, out bool staff)
    {
        staff = false;
        Require(requested is null || requested != Guid.Empty, 400, "INVALID_TENANT_ID");
        var identity = actor.Identity;
        Require(identity is not null, 401, "UNAUTHENTICATED");
        if (identity!.RoleKind == "SYSTEM" && identity.RoleCode == "SUPER_ADMIN" && identity.ScopeType == "PLATFORM")
            return requested;
        Require(identity.ScopeType == "TENANT" && identity.ScopeId is { } tenant && tenant != Guid.Empty && (requested is null || requested == tenant), 403, "INVOICE_READ_FORBIDDEN");
        staff = actor.AssociationInvoices(identity.ScopeId!.Value);
        return identity.ScopeId;
    }
}
