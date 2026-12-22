using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Common;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.TenantLifecycle.Queries.GetTenantLifecycleFacts;
/// <summary>Platform asks what is still open before it closes an association.</summary>
public sealed record GetTenantLifecycleFactsQuery(Guid TenantId) : IQuery<TenantLifecycleFacts>;

public sealed class GetTenantLifecycleFactsQueryHandler(ITenantLifecycleStore store, IBillingServiceActor caller) : IRequestHandler<GetTenantLifecycleFactsQuery, TenantLifecycleFacts>
{
    public const string Permission = "billing.tenant-lifecycle.read";

    public async Task<TenantLifecycleFacts> Handle(GetTenantLifecycleFactsQuery query, CancellationToken ct)
    {
        caller.PlatformCaller(query.TenantId, Permission);
        return new(await store.PendingInvoicesAsync(query.TenantId, ct), await store.CountUnreconciledAsync(query.TenantId, ct));
    }
}
