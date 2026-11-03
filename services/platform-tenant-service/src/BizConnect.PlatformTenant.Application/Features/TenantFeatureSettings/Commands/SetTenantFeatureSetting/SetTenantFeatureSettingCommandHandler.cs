using MediatR;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Domain.Rules;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.TenantFeatureSettings.Commands.SetTenantFeatureSetting;
public sealed class SetTenantFeatureSettingCommandHandler(ITenantOperationsReader reader, ITenantOperationsWriter writer, ITenantAccessAuthorizer accessAuthorizer, TimeProvider timeProvider, TenantOperationsActions tenantOperationsActions) : TenantOperationsContext(reader, writer), IRequestHandler<SetTenantFeatureSettingCommand, EffectiveFeatureResponse>
{
    public async Task<EffectiveFeatureResponse> Handle(SetTenantFeatureSettingCommand message, CancellationToken cancellationToken)
    {
        var tenantId = message.TenantId;
        var featureCode = message.FeatureCode;
        var request = message.Request;
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.FeatureConfigure);
        var enabled = request.Enabled;
        var at = timeProvider.GetUtcNow();
        {
            if (ImplementedCatalog.Definition.Features.Any(f => f.Code == featureCode && f.IsCore))
                throw new ApplicationValidationException("Basic membership access cannot be disabled.");
            return await writer.InLockAsync(tenantId, async locked =>
            {
                // Serialize preference writes with lifecycle/subscription changes on this tenant.
                var tenant = locked ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
                var definition = (await reader.FeaturesAsync(cancellationToken)).SingleOrDefault(item => item.Code == featureCode);
                if (definition is null || !string.Equals(definition.Code, featureCode, StringComparison.Ordinal))
                    throw new NotFoundException("The canonical feature code was not found.");
                var effective = (await tenantOperationsActions.ResolveTenantFeaturesAsync(tenantId, at, cancellationToken)).Features.Single(item => item.FeatureId == definition.FeatureId);
                TenantFeaturePreferences.EnsureCanWrite(tenant.Status, effective.PlatformEnabled, enabled);
                var key = TenantFeaturePreferences.Key(definition.Code);
                var preference = (await reader.PreferencesAsync(tenantId, cancellationToken)).SingleOrDefault(item => item.SettingKey == key);
                if (preference is null)
                {
                    preference = TenantSettingRules.Create(tenantId, key, enabled, at);
                    writer.AddPreference(preference);
                }
                else
                {
                    preference.Update(enabled, at);
                }

                await writer.SaveAsync("Feature preference changed concurrently.", cancellationToken);
                return effective with
                {
                    TenantEnabled = enabled,
                    OperationalEnabled = effective.PlatformEnabled && enabled
                };
            }, cancellationToken);
        }
    }
}
