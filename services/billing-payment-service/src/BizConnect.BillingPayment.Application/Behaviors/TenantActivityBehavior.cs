using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Common;
using MediatR;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Behaviors;
public sealed class TenantActivityBehavior<TRequest, TResponse>(IBillingActor actor, ITenantActivityGuard tenants) : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        var tenant = request switch
        {
            ITenantMutation mutation => mutation.TenantId,
            IOptionalTenantMutation mutation => mutation.TenantId,
            _ => (Guid? )null
        };
        if (actor.Identity?.ScopeType == "TENANT" && tenant is { } tenantId)
            await tenants.EnsureTenantAsync(tenantId, ct);
        return await next();
    }
}
