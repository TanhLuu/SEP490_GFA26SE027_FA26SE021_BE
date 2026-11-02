using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.ResolveTenantFeatures;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.ResolveTenantQuotas;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using BizConnect.PlatformTenant.Application.Features.TenantUsage;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantFeatureSettings.Commands.Set;
public sealed class SetCommandHandler(ITenantOperationsReader reader, ITenantOperationsWriter writer, ITenantAccessAuthorizer accessAuthorizer, TimeProvider timeProvider, IMediator mediator) : TenantOperationsContext(reader, writer), IRequestHandler<SetCommand, EffectiveFeatureResponse>
{
    public async Task<EffectiveFeatureResponse> Handle(SetCommand message, CancellationToken token)
    {
        var tenantId = message.TenantId;
        var featureCode = message.FeatureCode;
        var request = message.Request;
        var cancellationToken = token;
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
                var effective = (await mediator.Send(new ResolveTenantFeaturesQuery(tenantId, at), cancellationToken)).Features.Single(item => item.FeatureId == definition.FeatureId);
                TenantFeaturePreferences.EnsureCanWrite(tenant.Status, effective.PlatformEnabled, enabled);
                var key = TenantFeaturePreferences.Key(definition.Code);
                var preference = (await reader.PreferencesAsync(tenantId, cancellationToken)).SingleOrDefault(item => item.SettingKey == key);
                if (preference is null)
                {
                    preference = TenantSetting.Create(tenantId, key, enabled, at);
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
