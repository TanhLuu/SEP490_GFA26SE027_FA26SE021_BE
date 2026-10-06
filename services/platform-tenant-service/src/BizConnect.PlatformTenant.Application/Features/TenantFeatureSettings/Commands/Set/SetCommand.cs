using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantFeatureSettings.Commands.Set;

public sealed record SetCommand(
    Guid TenantId,
    string FeatureCode,
    UpdateTenantFeaturePreferenceRequest Request) : ICommand<EffectiveFeatureResponse>;
