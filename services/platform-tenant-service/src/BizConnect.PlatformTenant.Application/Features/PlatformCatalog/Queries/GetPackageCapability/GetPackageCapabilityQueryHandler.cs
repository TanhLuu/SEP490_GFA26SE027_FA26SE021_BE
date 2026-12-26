using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetPackageCapability;
public sealed class GetPackageCapabilityQueryHandler(PlatformCatalogActions platformCatalogActions) : IRequestHandler<GetPackageCapabilityQuery, PackageCapability?>
{
    public Task<PackageCapability?> Handle(GetPackageCapabilityQuery request, CancellationToken ct)
    {
        string[] allowed = request.Service switch
        {
            "community-event-service" => ["EVENT_CREATION", "SURVEYS", "VOTING"],
            "b2b-networking-service" => ["B2B_NETWORKING"],
            "company-membership-service" => ["AI_ACCESS"],
            "insights-audit-service" => ["ADVANCED_ANALYTICS", "REPORT_EXPORT", "AI_ACCESS", "B2B_NETWORKING", "EVENT_CREATION", "SURVEYS", "VOTING"],
            _ => []
        };
        if (request.TenantId == Guid.Empty || request.BoundTenant != request.TenantId.ToString("D") || !allowed.Contains(request.Code, StringComparer.Ordinal))
            return Task.FromResult<PackageCapability?>(null);
        return ReadAsync();
        async Task<PackageCapability?> ReadAsync() => await platformCatalogActions.ResolvePackageCapabilityAsync(request.TenantId, request.Code, ct);
    }
}
