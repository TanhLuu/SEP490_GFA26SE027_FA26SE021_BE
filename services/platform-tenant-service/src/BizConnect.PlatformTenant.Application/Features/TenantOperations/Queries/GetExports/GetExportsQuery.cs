using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.GetExports;

public sealed record GetExportsQuery(
    Guid TenantId) : IQuery<IReadOnlyList<TenantExportPackageResponse>>;
