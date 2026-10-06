using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenantOperations.Commands.ExpireQuotaOverride;

public sealed record ExpireQuotaOverrideCommand(
    Guid TenantId,
    Guid OverrideId) : ICommand<TenantQuotaOverrideResponse>;
