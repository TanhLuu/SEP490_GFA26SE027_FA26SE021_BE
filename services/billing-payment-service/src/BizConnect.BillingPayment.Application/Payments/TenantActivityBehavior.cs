using BizConnect.BillingPayment.Application.Configuration;
using MediatR;
namespace BizConnect.BillingPayment.Application.Payments;

public sealed class TenantActivityBehavior<TRequest, TResponse>(IBillingActor actor, ITenantActivityGuard tenants) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        var type = typeof(TRequest);
        if (actor.Identity?.ScopeType == "TENANT" && type.Name.EndsWith("Command", StringComparison.Ordinal)
            && type.GetProperty("TenantId")?.GetValue(request) is Guid tenant)
            await tenants.EnsureTenantAsync(tenant, ct);
        return await next();
    }
}
