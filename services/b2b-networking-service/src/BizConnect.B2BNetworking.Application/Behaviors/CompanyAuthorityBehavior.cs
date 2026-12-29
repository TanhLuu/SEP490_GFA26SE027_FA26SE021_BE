using BizConnect.B2BNetworking.Application.Abstractions.Messaging;
using BizConnect.B2BNetworking.Application.Features.Directory.Queries.GetCompanyDirectoryProfile;
using BizConnect.B2BNetworking.Application.Features.Directory.Queries.SearchCompanies;
using BizConnect.B2BNetworking.Application.Common;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Behaviors;

// Validates requested company IDs and refreshes target/directory projections.
// B2BPackageBehavior owns the live sender-status check before invoking the handler.
public sealed class CompanyAuthorityBehavior<TRequest, TResponse>(ICurrentActor actor, ICompanyAuthority source)
    : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        if (request is ISystemRequest) return await next();
        var type = typeof(TRequest);
        if (type.Namespace is null || !type.Namespace.StartsWith("BizConnect.B2BNetworking.Application", StringComparison.Ordinal) ||
            type.Name.Contains("Projection", StringComparison.Ordinal)) return await next();
        var mutation = type.Name.EndsWith("Command", StringComparison.Ordinal);
        var directory = type.Name is "SearchCompaniesQuery" or "GetCompanyDirectoryProfileQuery" or "SearchBusinessNeedsQuery" ||
            type.Name == "GetBusinessNeedQuery" && type.GetProperty("OwnerCompanyId")?.GetValue(request) is null || type.Namespace.Contains(".Features.Matching.", StringComparison.Ordinal);
        if (actor.CompanyId is { } own)
        {
            if ((type.Name != "SearchBusinessNeedsQuery" && !type.Namespace.Contains(".Features.Directory.", StringComparison.Ordinal) && type.GetProperty("CompanyId")?.GetValue(request) is Guid requested && requested != own) ||
                type.GetProperty("OwnerCompanyId")?.GetValue(request) is Guid owner && owner != own)
                throw new RequestFailure(403, "COMPANY_CONTEXT_MISMATCH");
        }
        // The answer names companies of the requested association only, so only those are read again.
        if (directory) await source.RefreshDirectoryAsync(
            type.GetProperty("TenantId")?.GetValue(request) is Guid tenant && tenant != Guid.Empty ? tenant : null, ct);
        if (mutation)
            foreach (var property in new[] { "FromCompanyId", "ToCompanyId", "TargetCompanyId" })
                if (type.GetProperty(property)?.GetValue(request) is Guid company && company != actor.CompanyId)
                    if (!await source.RefreshAsync(company, ct)) throw new RequestFailure(403, "ACTIVE_COMPANY_REQUIRED");
        return await next();
    }
}
