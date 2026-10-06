using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenantOperations.Commands.CreateQuotaOverride;

public sealed record CreateQuotaOverrideCommand(
    Guid TenantId,
    CreateQuotaOverrideRequest Request) : ICommand<TenantQuotaOverrideResponse>;
