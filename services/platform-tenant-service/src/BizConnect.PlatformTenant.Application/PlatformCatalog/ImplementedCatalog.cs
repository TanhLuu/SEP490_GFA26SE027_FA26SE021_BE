using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.PlatformCatalog;

public sealed record CatalogCapability(string Code, string Name, string Description, string? Unit,
    string Consumer, string? FeatureCode = null, bool IsCore = false);
public sealed record BillingPeriodOption(BillingPeriod Code, string Name);
public sealed record ImplementedCatalogResponse(IReadOnlyList<CatalogCapability> Features,
    IReadOnlyList<CatalogCapability> Quotas, IReadOnlyList<BillingPeriodOption> BillingPeriods);

// Codes represent enforced operations, never arbitrary administrator-entered flags.
public static class ImplementedCatalog
{
    public const string ActiveMembers = "ACTIVE_MEMBERS";
    public const string EventsPerMonth = "EVENTS_PER_MONTH";
    public const string MembershipActivation = "MEMBERSHIP_ACTIVATION";
    public const string EventCreation = "EVENT_CREATION";
    public static readonly ImplementedCatalogResponse Definition = CreateDefinition();

    private static ImplementedCatalogResponse CreateDefinition()
    {
        var catalog = ServiceCapabilityCatalog.LoadEmbedded();
        return new(catalog.Features, catalog.Quotas,
            [new(BillingPeriod.MONTHLY, "Theo tháng"), new(BillingPeriod.YEARLY, "Theo năm")]);
    }

    public static void ValidateConfiguration(PlanConfigurationRequest configuration, DateTimeOffset now)
    {
        if (configuration.Features is null || configuration.Features.Any(f => f is null || f.Quotas is null || f.Quotas.Any(q => q is null)))
            throw new ApplicationValidationException("Features and nested Quotas must be arrays.");
        ValidatePrice(configuration.PriceAmount);
        if (!Enum.IsDefined(configuration.BillingPeriod))
            throw new ApplicationValidationException("Choose a supported billing period and a non-negative price.");
        var from = configuration.EffectiveFrom ?? now;
        if (from == default || (configuration.EffectiveTo is { } to && to <= from))
            throw new ApplicationValidationException("EffectiveTo must be later than EffectiveFrom.");
        if (configuration.Features.Select(f => f.Code).Distinct(StringComparer.Ordinal).Count() != configuration.Features.Count)
            throw new ApplicationValidationException("Each feature may be selected only once.");
        foreach (var feature in configuration.Features)
        {
            if (!Definition.Features.Any(f => f.Code == feature.Code))
                throw new ApplicationValidationException("Choose an implemented system feature.");
            if (feature.Quotas.Select(q => q.Code).Distinct(StringComparer.Ordinal).Count() != feature.Quotas.Count)
                throw new ApplicationValidationException("Each feature quota may appear only once.");
            foreach (var quota in feature.Quotas)
            {
                ValidateAiLimit(quota.Code, quota.LimitValue);
                if (!Definition.Quotas.Any(q => q.Code == quota.Code && q.FeatureCode == feature.Code) ||
                    quota.LimitValue < 0 || quota.LimitValue != decimal.Truncate(quota.LimitValue))
                    throw new ApplicationValidationException("Use non-negative whole limits belonging to the selected feature.");
            }
        }
    }
    public static void ValidatePrice(decimal price)
    {
        if (price != decimal.Truncate(price) || price is < 1000 or > 50_000_000)
            throw new ApplicationValidationException("Giá gói phải là số nguyên từ 1.000 đến 50.000.000 đồng.", "PLAN_PRICE_OUT_OF_RANGE");
    }

    public static void ValidateAiLimit(string code, decimal value)
    {
        var maximum = code == "AI_OUTPUT_TOKENS" ? int.MaxValue : 9007199254740991m;
        if (code.StartsWith("AI_", StringComparison.Ordinal) && (value < 0 || value != decimal.Truncate(value) || value > maximum))
            throw new ApplicationValidationException("AI token limits must be whole numbers within the supported range.");
    }

}
