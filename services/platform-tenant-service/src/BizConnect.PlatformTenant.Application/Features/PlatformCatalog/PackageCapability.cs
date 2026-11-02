using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
public sealed record PackageCapability(Guid TenantId, string Code, bool IsEnabled, DateTimeOffset EvaluatedAt, DateTimeOffset ValidUntil);
