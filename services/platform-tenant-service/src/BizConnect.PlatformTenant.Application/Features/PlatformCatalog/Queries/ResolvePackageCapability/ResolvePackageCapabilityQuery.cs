using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.ResolvePackageCapability;
public sealed record ResolvePackageCapabilityQuery(Guid TenantId, string Code) : IRequest<PackageCapability>;
