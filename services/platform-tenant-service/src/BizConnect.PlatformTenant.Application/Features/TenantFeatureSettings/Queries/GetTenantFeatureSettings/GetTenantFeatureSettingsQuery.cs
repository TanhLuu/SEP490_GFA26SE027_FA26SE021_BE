using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;

namespace BizConnect.PlatformTenant.Application.Features.TenantFeatureSettings.Queries.GetTenantFeatureSettings;
public sealed record GetTenantFeatureSettingsQuery(Guid TenantId) : IQuery<EffectiveEntitlementsResponse>;
