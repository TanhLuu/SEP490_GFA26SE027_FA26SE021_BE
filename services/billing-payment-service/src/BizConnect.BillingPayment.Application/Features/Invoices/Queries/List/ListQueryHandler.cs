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
public sealed class ListQueryHandler(IInvoiceStore storeInvoiceStore, IBillingActor actor, BizConnect.BillingPayment.Application.Features.EventFeeRefunds.IEventFeeRefundStore? refunds = null, IFinanceCompanyLookup? companies = null) : IRequestHandler<ListQuery, Page<InvoiceResultV1>>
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
            query = query with { PayerType = PayerType.COMPANY, PayerId = company };
        }
        else
        {
            scope = ReadScope(query.TenantId, out var staff);
            if (staff)
            {
                // Staff read what companies pay the association, never its own platform subscription.
                Require(query.PayerType is null or PayerType.COMPANY, 403, "INVOICE_READ_FORBIDDEN");
                query = query with { PayerType = PayerType.COMPANY };
            }
            else if (PlatformInvoiceScope.IsSuperAdmin(identity))
            {
                // Only what associations pay the platform: platform subscription invoices.
                Require(query.SourceType is null or InvoiceSourceType.PLATFORM_SUBSCRIPTION, 403, "INVOICE_READ_FORBIDDEN");
                query = query with { SourceType = InvoiceSourceType.PLATFORM_SUBSCRIPTION };
            }
        }
        Require(query.PaidFromDate.HasValue == query.PaidToDate.HasValue, 400, "INVALID_REVENUE_PERIOD");
        if (query.PaidFromDate is { } from && query.PaidToDate is { } to)
            RevenuePeriod.Range(from, to);
        Require(query.FromDate.HasValue == query.ToDate.HasValue, 400, "INVALID_INVOICE_PERIOD");
        if (query.FromDate is { } issuedFrom && query.ToDate is { } issuedTo)
            RevenuePeriod.Range(issuedFrom, issuedTo);
        var search = query.Search?.Trim();
        Require(search is null || search.Length <= 100 && !search.Any(char.IsControl), 400, "INVALID_INVOICE_FILTER");
        query = query with { Search = string.IsNullOrEmpty(search) ? null : search };
        Require(query.Page is> 0 and <= 100000 && query.PageSize is> 0 and <= 100, 400, "INVALID_PAGINATION");
        Require((query.SourceType is null || Enum.IsDefined(query.SourceType.Value)) && (query.PayerType is null || Enum.IsDefined(query.PayerType.Value)) && (query.Status is null || Enum.IsDefined(query.Status.Value)) && query.SourceId != Guid.Empty && query.PayerId != Guid.Empty, 400, "INVALID_INVOICE_FILTER");
        // Only an association searches by payer name; text that is clearly an invoice number needs no name lookup.
        var searchPayers = query.Search is { } term && identity?.ScopeType == "TENANT" && companies is not null && !term.StartsWith("INV-", StringComparison.OrdinalIgnoreCase)
            ? await companies.SearchCompaniesAsync(term, ct)
            : [];
        var page = await storeInvoiceStore.ListAsync(query, scope, searchPayers, ct);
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
