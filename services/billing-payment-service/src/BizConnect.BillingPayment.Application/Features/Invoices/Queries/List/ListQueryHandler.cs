using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Common;
using MediatR;
using BizConnect.BillingPayment.Application.Features.AssociationRevenue;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using static BizConnect.BillingPayment.Application.Features.Invoices.InvoiceUseCaseRules;

namespace BizConnect.BillingPayment.Application.Features.Invoices.Queries.List;
public sealed class ListQueryHandler(IInvoiceStore storeInvoiceStore, IBillingActor actor, BizConnect.BillingPayment.Application.Features.EventFeeRefunds.IEventFeeRefundStore? refunds = null) : IRequestHandler<ListQuery, Page<InvoiceResultV1>>
{
    public async Task<Page<InvoiceResultV1>> Handle(ListQuery command, CancellationToken ct)
    {
        var query = command.Query;
        Guid? scope;
        var identity = actor.Identity;
        if (identity is { RoleKind: "SYSTEM", RoleCode: "BUSINESS_OWNER", ScopeType: "COMPANY", ScopeId: { } company } && company != Guid.Empty)
        {
            // Historical payer access does not depend on current membership of the receiving association.
            Require(query.TenantId != Guid.Empty, 400, "INVALID_TENANT_ID");
            Require((query.PayerType is null || query.PayerType == PayerType.COMPANY) && (query.PayerId is null || query.PayerId == company), 403, "INVOICE_READ_FORBIDDEN");
            scope = query.TenantId;
            query = new InvoiceQuery
            {
                TenantId = query.TenantId,
                SourceType = query.SourceType,
                SourceId = query.SourceId,
                PayerType = PayerType.COMPANY,
                PayerId = company,
                Status = query.Status,
                OverdueOnly = query.OverdueOnly,
                PaidFromDate = query.PaidFromDate,
                PaidToDate = query.PaidToDate,
                Page = query.Page,
                PageSize = query.PageSize
            };
        }
        else
        {
            scope = ReadScope(query.TenantId, out var staff);
            if (staff)
            {
                // Staff read what companies pay the association, never its own platform subscription.
                Require(query.PayerType is null or PayerType.COMPANY, 403, "INVOICE_READ_FORBIDDEN");
                query = new InvoiceQuery
                {
                    TenantId = query.TenantId,
                    SourceType = query.SourceType,
                    SourceId = query.SourceId,
                    PayerType = PayerType.COMPANY,
                    PayerId = query.PayerId,
                    Status = query.Status,
                    OverdueOnly = query.OverdueOnly,
                    PaidFromDate = query.PaidFromDate,
                    PaidToDate = query.PaidToDate,
                    Page = query.Page,
                    PageSize = query.PageSize
                };
            }
            else if (PlatformInvoiceScope.IsSuperAdmin(identity))
            {
                // Only what associations pay the platform: platform subscription invoices.
                Require(query.SourceType is null or InvoiceSourceType.PLATFORM_SUBSCRIPTION, 403, "INVOICE_READ_FORBIDDEN");
                query = new InvoiceQuery
                {
                    TenantId = query.TenantId,
                    SourceType = InvoiceSourceType.PLATFORM_SUBSCRIPTION,
                    SourceId = query.SourceId,
                    PayerType = query.PayerType,
                    PayerId = query.PayerId,
                    Status = query.Status,
                    OverdueOnly = query.OverdueOnly,
                    PaidFromDate = query.PaidFromDate,
                    PaidToDate = query.PaidToDate,
                    Page = query.Page,
                    PageSize = query.PageSize
                };
            }
        }
        Require(query.PaidFromDate.HasValue == query.PaidToDate.HasValue, 400, "INVALID_REVENUE_PERIOD");
        if (query.PaidFromDate is { } from && query.PaidToDate is { } to)
            RevenuePeriod.Range(from, to);
        Require(query.Page is> 0 and <= 100000 && query.PageSize is> 0 and <= 100, 400, "INVALID_PAGINATION");
        Require((query.SourceType is null || Enum.IsDefined(query.SourceType.Value)) && (query.PayerType is null || Enum.IsDefined(query.PayerType.Value)) && (query.Status is null || Enum.IsDefined(query.Status.Value)) && query.SourceId != Guid.Empty && query.PayerId != Guid.Empty, 400, "INVALID_INVOICE_FILTER");
        var page = await storeInvoiceStore.ListAsync(query, scope, ct);
        var items = await BizConnect.BillingPayment.Application.Features.EventFeeRefunds.EventFeeRefundRules.WithRefundsAsync(refunds, page.Items.Select(View).ToArray(), ct);
        return new(items, page.PageNumber, page.PageSize, page.Total);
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
