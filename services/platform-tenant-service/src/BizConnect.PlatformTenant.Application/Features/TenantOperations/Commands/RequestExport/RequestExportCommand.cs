using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.RequestExport;

public sealed record RequestExportCommand(
    Guid TenantId) : ICommand<TenantExportPackageResponse>;
