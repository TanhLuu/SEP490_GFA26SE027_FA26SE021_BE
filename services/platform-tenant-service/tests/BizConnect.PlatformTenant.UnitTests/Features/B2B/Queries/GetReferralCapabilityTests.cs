using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.B2B.Queries.GetReferralCapability;

namespace BizConnect.PlatformTenant.UnitTests.Features.B2B.Queries;

// FN-017-01 View features, quotas and usage
public sealed class GetReferralCapabilityTests
{
    private readonly FakeTenantStore _store = new();

    [Fact, UnitCase("FN-017-01", "UTCID01", "N", Pre = "Paid active snapshot includes MEMBER_REFERRAL (historical catalog code)", Input = "Tenant capability query",
        Return = "Purchased active feature enabled", Exception = "None")]
    public async Task FN017_01_UTCID01_ReturnsPurchasedOperationalCapability()
    {
        // Historical paid snapshots may still contain this retired catalog code.
        var feature = FeatureDefinitionRules.Create("MEMBER_REFERRAL", "Member referral", null, CatalogStatus.ACTIVE);
        _store.Features.Add(feature);
        var version = _store.Row!.Subscriptions[0].PlanVersion;
        version.Features.Add(new PlanVersionFeature { PlanVersionId = version.PlanVersionId, FeatureId = feature.FeatureId, Feature = feature });

        var result = await new GetReferralCapabilityQueryHandler(_store, new TestClock(), new TenantOperationsActions(_store)).Handle(new(TestData.TenantId), default);

        Assert.True(result.IsEnabled);
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-017-01", "UTCID02", "A", Pre = "Tenant suspended", Input = "Capability query",
        Return = "Feature unavailable", Exception = "None")]
    public async Task FN017_01_UTCID02_SuspensionDisablesCapability()
    {
        _store.Row!.Suspend(TestData.AccountId, "Review", TestData.Now);

        var result = await new GetReferralCapabilityQueryHandler(_store, new TestClock(), new TenantOperationsActions(_store)).Handle(new(TestData.TenantId), default);

        Assert.False(result.IsEnabled);
    }
}
