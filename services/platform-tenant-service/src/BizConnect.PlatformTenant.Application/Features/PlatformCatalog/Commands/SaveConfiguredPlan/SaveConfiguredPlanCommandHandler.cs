using MediatR;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.SaveConfiguredPlan;
public sealed class SaveConfiguredPlanCommandHandler(IPlanCatalogStore planStore, IFeatureCatalogStore featureStore, IQuotaCatalogStore quotaStore, ICatalogWriteStore writer) : IRequestHandler<SaveConfiguredPlanCommand>
{
    public async Task Handle(SaveConfiguredPlanCommand request, CancellationToken ct)
    {
        var plan = request.Plan;
        var creating = request.Creating;
        var configuration = request.Configuration;
        var now = request.Now;
        ImplementedCatalog.ValidateConfiguration(configuration, now);
        await writer.InTransactionAsync(async () =>
        {
            if (creating)
                writer.Add(plan);
            else if (await writer.LockPlanAsync(plan.PlanId, ct)is null)
                throw new NotFoundException("Platform plan was not found.");
            var versions = await planStore.VersionsAsync(plan.PlanId, true, ct);
            var previous = versions.OrderByDescending(v => v.VersionNo).FirstOrDefault();
            if (!creating && configuration.ExpectedPlanVersionId != previous?.PlanVersionId)
                throw new ConflictException("The package configuration has changed. Reload before editing.");
            if (previous is not null && configuration.BillingPeriod != previous.BillingPeriod)
                throw new ApplicationValidationException("The billing period of an established package cannot be changed. Create a separate package for a different period.");
            var featureRows = (await featureStore.GetFeaturesAsync(null, ct)).ToList();
            var quotaRows = (await quotaStore.GetQuotasAsync(ct)).ToList();
            var selected = new List<Guid>();
            var limits = new List<(Guid QuotaId, decimal LimitValue)>();
            foreach (var item in configuration.Features)
            {
                var definition = ImplementedCatalog.Definition.Features.Single(f => f.Code == item.Code);
                var feature = featureRows.SingleOrDefault(f => f.Code == item.Code);
                if (feature is null)
                {
                    feature = FeatureDefinition.Create(definition.Code, definition.Name, definition.Description, CatalogStatus.ACTIVE);
                    writer.Add(feature);
                    featureRows.Add(feature);
                }

                if (feature.Status != CatalogStatus.ACTIVE)
                    throw new ApplicationValidationException("An inactive feature cannot be selected for a new configuration.");
                selected.Add(feature.FeatureId);
                foreach (var limit in item.Quotas)
                {
                    var supported = ImplementedCatalog.Definition.Quotas.Single(q => q.Code == limit.Code);
                    var quota = quotaRows.SingleOrDefault(q => q.Code == limit.Code);
                    if (quota is null)
                    {
                        quota = QuotaDefinition.Create(supported.Code, supported.Name, supported.Unit, supported.Description);
                        writer.Add(quota);
                        quotaRows.Add(quota);
                    }

                    limits.Add((quota.QuotaId, limit.LimitValue));
                }
            }

            // A metadata/status-only edit must not replace a purchased snapshot or publish a duplicate.
            var modelPolicy = configuration.AiModels ?? previous?.AiModels;
            var same = previous is not null && previous.PriceAmount == configuration.PriceAmount && previous.BillingPeriod == configuration.BillingPeriod && (previous.AiModels ?? []).SequenceEqual(modelPolicy ?? []) && previous.Features.Select(f => f.FeatureId).ToHashSet().SetEquals(selected) && previous.Quotas.Select(q => (q.QuotaId, q.LimitValue)).ToHashSet().SetEquals(limits) && (configuration.EffectiveFrom is null || configuration.EffectiveFrom == previous.EffectiveFrom) && configuration.EffectiveTo == previous.EffectiveTo;
            if (!same)
            {
                if (ImplementedCatalog.RequiresAiModels(configuration.Features.Select(f => f.Code), configuration.Features.SelectMany(f => f.Quotas).Select(q => (q.Code, q.LimitValue))) && (modelPolicy is null || modelPolicy.Count == 0))
                    throw new ApplicationValidationException("Select AI models for the new package configuration.");
                var start = configuration.EffectiveFrom ?? now;
                if (previous is not null)
                {
                    if (start <= previous.EffectiveFrom)
                        throw new ConflictException("The new configuration must start after the latest configuration, without overlap.");
                    previous.SupersedeAt(start);
                }

                var version = PlanVersion.Create(plan.PlanId, checked((previous?.VersionNo ?? 0) + 1), configuration.PriceAmount, configuration.BillingPeriod, start, configuration.EffectiveTo, now, selected, limits, modelPolicy);
                writer.Add(version);
            }

            await writer.SaveChangesAsync(ct);
        }, true, "The package conflicts with concurrently saved catalog data.", ct);
    }
}
