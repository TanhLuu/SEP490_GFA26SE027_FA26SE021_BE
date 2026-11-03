using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.AiEntitlements;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.UnitTests.Features.AiEntitlements;

// FN-017-04 Synchronize AI entitlement snapshots
public sealed class AiEntitlementsActionsTests
{
    private readonly FakeAiEntitlements _ai = new();
    private readonly TestClock _clock = new();
    private AiEntitlementsActions Actions() => new(_ai, _ai, _clock, _ai, new TenantOperationsActions(_ai));
    private void GrantChat(long? allowance)
    {
        var state = _ai.Tenants[TestData.TenantId];
        var feature = new FeatureDefinition { FeatureId = Guid.NewGuid(), Code = "AI_ACCESS", Name = "AI chat", Status = CatalogStatus.ACTIVE };
        state.Features.Add(feature);
        var version = state.Row!.Subscriptions[0].PlanVersion;
        version.Features.Add(new PlanVersionFeature { PlanVersionId = version.PlanVersionId, FeatureId = feature.FeatureId, Feature = feature });
        version.AiModelPolicyJson = "[{\"ProviderCode\":\"local\",\"ModelCode\":\"chat\"}]";
        if (allowance is { } limit)
        {
            var quota = new QuotaDefinition { QuotaId = Guid.NewGuid(), Code = "AI_QUESTIONS_PER_MEMBER_MONTH", Name = "Questions", Unit = "question" };
            version.Quotas.Add(new PlanVersionQuota { PlanVersionId = version.PlanVersionId, QuotaId = quota.QuotaId, Quota = quota, LimitValue = limit });
        }
    }

    [Fact, UnitCase("FN-017-04", "UTCID01", "N", Pre = "ACTIVE paid tenant with chat feature, model and allowance", Input = "Evaluate AI_ACCESS",
        Return = "Purchased model and positive entitlement", Exception = "None")]
    public async Task FN017_04_UTCID01_GrantsOnlyPurchasedAiCapability()
    {
        GrantChat(10);

        var result = await Actions().EvaluateAiEntitlementAsync(TestData.TenantId, "AI_ACCESS", default);

        Assert.True(result.IsEntitled);
        Assert.Equal("chat", Assert.Single(result.AiModels!).ModelCode);
        Assert.Equal(TestData.TenantId, Assert.Single(_ai.Fences).Tenant);
    }

    [Fact, UnitCase("FN-017-04", "UTCID02", "A", Pre = "Chat feature exists without purchased question allowance", Input = "Evaluate AI_ACCESS",
        Return = "No entitlement granted", Exception = "None")]
    public async Task FN017_04_UTCID02_MissingQuestionAllowanceCannotGrantChat()
    {
        GrantChat(null);

        var result = await Actions().EvaluateAiEntitlementAsync(TestData.TenantId, "AI_ACCESS", default);

        Assert.False(result.IsEntitled);
    }

    [Fact, UnitCase("FN-017-04", "UTCID03", "B", Pre = "Paid term ends in 15 seconds; normal lease is 60 seconds", Input = "Evaluate entitlement",
        Return = "Lease clipped to term end", Exception = "None")]
    public async Task FN017_04_UTCID03_LeaseNeverOutlivesPaidTerm()
    {
        _ai.Tenants[TestData.TenantId].Row!.Subscriptions[0].EndsAt = _clock.Now.AddSeconds(15);

        var result = await Actions().EvaluateAiEntitlementAsync(TestData.TenantId, "B2B_NETWORKING", default);

        Assert.Equal(_clock.Now.AddSeconds(15), result.EffectiveUntil);
    }

    [Fact, UnitCase("FN-017-04", "UTCID04", "B", Pre = "Valid stored state", Input = "Lease duration 9 seconds; minimum 10",
        Return = "No entitlement evaluation", Exception = "InvalidOperationException")]
    public async Task FN017_04_UTCID04_RejectsUnsafeLeaseDuration()
    {
        _ai.ValiditySeconds = 9;

        await Assert.ThrowsAsync<InvalidOperationException>(() => Actions().EvaluateAiEntitlementAsync(TestData.TenantId, "AI_ACCESS", default));
        Assert.Empty(_ai.Fences);
    }
}
