using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;

namespace BizConnect.PlatformTenant.Application.Features.TenantFeatureSettings.Commands.SetTenantFeatureSetting;
public sealed record SetTenantFeatureSettingCommand(Guid TenantId, string FeatureCode, UpdateTenantFeaturePreferenceRequest Request) : ICommand<EffectiveFeatureResponse>;
