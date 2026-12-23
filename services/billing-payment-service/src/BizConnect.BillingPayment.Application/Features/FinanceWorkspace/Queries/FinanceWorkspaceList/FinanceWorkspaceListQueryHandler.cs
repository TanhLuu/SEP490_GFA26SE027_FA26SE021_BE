using BizConnect.BillingPayment.Application.Features.FinanceWorkspace;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;
using static BizConnect.BillingPayment.Application.Features.FinanceWorkspace.FinanceWorkspaceRules;

namespace BizConnect.BillingPayment.Application.Features.FinanceWorkspace.Queries.FinanceWorkspaceList;
public sealed class FinanceWorkspaceListQueryHandler(IBillingActor actor, IFinanceWorkspaceStore store, IFinanceTenantLookup tenants) : IRequestHandler<FinanceWorkspaceListQuery, FinanceInvoicePage>
{
    public async Task<FinanceInvoicePage> Handle(FinanceWorkspaceListQuery command, CancellationToken ct)
    {
        var query = command.query;
        Authorize();
        Page(query.Page, query.PageSize);
        Page(query.UnlinkedPage, query.PageSize);
        BillingActor.Require(query.TenantId != Guid.Empty && (query.SourceType is null || Enum.IsDefined(query.SourceType.Value)) && (query.Status is null || Enum.IsDefined(query.Status.Value)) && query.DateField is "CREATED" or "PAID" or "DUE", 400, "INVALID_FINANCE_FILTER");
        var search = query.Search?.Trim();
        BillingActor.Require(search is null || search.Length <= 100 && !search.Any(char.IsControl), 400, "INVALID_FINANCE_FILTER");
        Guid[] searchTenants = [];
        if (!string.IsNullOrEmpty(query.SearchTenantIds))
        {
            var values = query.SearchTenantIds.Split(',');
            BillingActor.Require(!string.IsNullOrEmpty(search) && values.Length <= 100 && values.All(value => Guid.TryParse(value, out var id) && id != Guid.Empty), 400, "INVALID_FINANCE_FILTER");
            searchTenants = values.Select(Guid.Parse).Distinct().ToArray();
        }
        BillingActor.Require(query.FromDate.HasValue == query.ToDate.HasValue, 400, "INVALID_FINANCE_PERIOD");
        DateTimeOffset? from = null, to = null;
        if (query.FromDate is { } start && query.ToDate is { } end)
        {
            BillingActor.Require(start > DateOnly.MinValue && start <= end && end.DayNumber - start.DayNumber < 366 && end < DateOnly.MaxValue, 400, "INVALID_FINANCE_PERIOD");
            from = new DateTimeOffset(start.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7)).ToUniversalTime();
            to = new DateTimeOffset(end.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7)).ToUniversalTime();
        }

        if (!string.IsNullOrEmpty(search))
            searchTenants = searchTenants.Union(await tenants.SearchAsync(search, ct)).ToArray();
        return await store.ListAsync(new(query.TenantId, query.SourceType, query.Status, string.IsNullOrEmpty(search) ? null : search, from, to, query.DateField, query.Page, query.PageSize, query.UnlinkedPage, searchTenants, query.OverdueOnly, query.ExcludeOverdue), ct);
    }

    private void Authorize()
    {
        var identity = actor.Identity;
        BillingActor.Require(identity is not null, 401, "UNAUTHENTICATED");
        BillingActor.Require(identity is { RoleKind: "SYSTEM", RoleCode: "SUPER_ADMIN", ScopeType: "PLATFORM" }, 403, "PLATFORM_FINANCE_FORBIDDEN");
    }
}
