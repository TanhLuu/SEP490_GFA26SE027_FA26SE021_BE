using MediatR;
namespace BizConnect.CompanyMembership.Application.Business;

// Read access remains available; every tenant-scoped CQRS mutation checks Platform availability.
public sealed class TenantOperationalBehavior<TRequest, TResponse>(ITargetTenantValidation tenants) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        var type = typeof(TRequest);
        if (type.Namespace?.StartsWith("BizConnect.CompanyMembership.Application.Features", StringComparison.Ordinal) == true
            && type.Name.EndsWith("Command", StringComparison.Ordinal) && type.GetProperty("TenantId")?.GetValue(request) is Guid tenant)
            await MembershipRules.TenantAsync(tenants, tenant, ct);
        return await next();
    }
}
