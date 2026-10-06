using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.GetExport;

public sealed record GetExportQuery(
    Guid TenantId,
    Guid ExportPackageId) : IQuery<TenantExportPackageResponse>;
