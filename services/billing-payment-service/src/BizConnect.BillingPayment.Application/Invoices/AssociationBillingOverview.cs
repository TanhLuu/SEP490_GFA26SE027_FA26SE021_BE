using BizConnect.BillingPayment.Application.Configuration;
using MediatR;

namespace BizConnect.BillingPayment.Application.Invoices;

public sealed record MonthlyCollection(int Year, int Month, decimal Amount);
public sealed record AssociationBillingOverview(int InvoiceCount, int PaidCount, int OverdueCount,
    decimal CollectedAmount, DateTimeOffset EvaluatedAt,
    IReadOnlyList<MonthlyCollection> Months);
public sealed record AssociationBillingOverviewQuery(Guid TenantId) : IRequest<AssociationBillingOverview>;
public interface IAssociationBillingOverviewStore
{
    Task<AssociationBillingOverview> ReadAsync(Guid tenantId, DateTimeOffset now, CancellationToken ct);
}
public sealed class AssociationBillingOverviewHandler(IBillingActor actor, IAssociationBillingOverviewStore store,
    TimeProvider clock) : IRequestHandler<AssociationBillingOverviewQuery, AssociationBillingOverview>
{
    public Task<AssociationBillingOverview> Handle(AssociationBillingOverviewQuery request, CancellationToken ct)
    {
        actor.Association(request.TenantId);
        return store.ReadAsync(request.TenantId, clock.GetUtcNow(), ct);
    }
}
