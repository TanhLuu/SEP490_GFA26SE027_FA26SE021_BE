using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetPackageCapability;
public sealed record GetPackageCapabilityQuery(Guid TenantId, string Code, string? Service, string? BoundTenant) : IRequest<PackageCapability?>;
