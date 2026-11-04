using MediatR;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Domain.Rules;

using BizConnect.PlatformTenant.Application.Common;
using Microsoft.Extensions.Logging;

namespace BizConnect.PlatformTenant.Application.Features.TenantFeatureSettings.Commands.SetTenantFeatureSetting;
public sealed class SetTenantFeatureSettingCommandHandler(ITenantOperationsReader reader, ITenantOperationsWriter writer, ICurrentAccount account, TimeProvider timeProvider, TenantOperationsActions tenantOperationsActions, ILogger<SetTenantFeatureSettingCommandHandler> logger) : TenantOperationsContext(reader, writer), IRequestHandler<SetTenantFeatureSettingCommand, EffectiveFeatureResponse>
{
    public async Task<EffectiveFeatureResponse> Handle(SetTenantFeatureSettingCommand message, CancellationToken cancellationToken)
    {
        var tenantId = message.TenantId;
        var featureCode = message.FeatureCode;
        var request = message.Request;
        // IsSuperAdmin is projected from live IAM SYSTEM authority at PLATFORM scope, not JWT role claims.
        if (!account.IsAuthenticated || !account.IsSuperAdmin || account.AccountId is not { } actorId ||
            !account.HasPermission(TenantFeaturePermissions.Configure))
            throw new ForbiddenException("Only the platform administrator may configure association features.");
        if (tenantId == Guid.Empty)
            throw new ApplicationValidationException("A tenant is required.");
        var enabled = request.Enabled;
        var at = timeProvider.GetUtcNow();
        {
            if (ImplementedCatalog.Definition.Features.Any(f => f.Code == featureCode && f.IsCore))
                throw new ApplicationValidationException("Basic membership access cannot be disabled.");
            var result = await writer.InLockAsync(tenantId, async locked =>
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
                return (Before: effective.TenantEnabled, Feature: effective with
                {
                    TenantEnabled = enabled,
                    OperationalEnabled = effective.PlatformEnabled && enabled
                });
            }, cancellationToken);
            logger.LogInformation("Association feature configured by {ActorId}: tenant {TenantId}, feature {FeatureCode}, enabled {Before} -> {After} at {ChangedAt}",
                actorId, tenantId, featureCode, result.Before, enabled, at);
            return result.Feature;
        }
    }
}
