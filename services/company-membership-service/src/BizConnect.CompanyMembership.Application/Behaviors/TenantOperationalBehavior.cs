using MediatR;
using BizConnect.CompanyMembership.Application.Abstractions.Messaging;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Behaviors;
// Read access remains available; every tenant-scoped CQRS mutation checks Platform availability.
public sealed class TenantOperationalBehavior<TRequest, TResponse>(ITargetTenantValidation tenants) : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        if (request is ITenantMutation mutation)
            await MembershipRules.TenantAsync(tenants, mutation.TenantId, ct);
        return await next();
    }
}
