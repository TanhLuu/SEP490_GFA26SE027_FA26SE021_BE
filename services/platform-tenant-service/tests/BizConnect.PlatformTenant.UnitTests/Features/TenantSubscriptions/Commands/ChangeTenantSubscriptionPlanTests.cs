using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.ChangeTenantSubscriptionPlan;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSubscriptions.Commands;

// FN-016-02 Purchase renewal or change plan
public sealed class ChangeTenantSubscriptionPlanTests
{
    private readonly TenantSubscriptionsWorld _w = new();

    private Task<SubscriptionChangeResponse> Change(bool consent = true) =>
        new ChangeTenantSubscriptionPlanCommandHandler(_w.Access(), _w.Clock, _w.Actions()).Handle(new(TestData.TenantId, _w.Store.Target.PlanVersionId, SubscriptionOperation.CHANGE_PLAN, consent), default);

    [Fact, UnitCase("FN-016-02", "UTCID01", "N", Pre = "Association on an active plan", Input = "Different plan with explicit time-loss consent",
        Return = "Unpaid change and immutable instruction; current remains usable", Exception = "None")]
    public async Task FN016_02_UTCID01_CreatesChangeInstructionWithoutEndingUnpaidCurrentTerm()
    {
        var current = _w.Store.Row!.Subscriptions[0];
        var end = current.EndsAt;

        var result = await Change();

        Assert.True(result.Subscription.ActivatesImmediatelyOnPayment);
        Assert.Equal((_w.Clock.Now, TenantSubscriptionStatus.PENDING_PAYMENT), (result.Subscription.StartsAt, result.Subscription.Status));
        Assert.Equal((TenantSubscriptionStatus.ACTIVE, end), (current.Status, current.EndsAt));
        var source = JsonSerializer.Deserialize<PlatformSubscriptionInvoiceRequested>(Assert.Single(_w.Store.Outbox).Payload, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

        Assert.True(source.ActivateImmediately);
    }

    [Fact, UnitCase("FN-016-02", "UTCID02", "A", Pre = "Association on an active plan", Input = "Change plan without consent",
        Return = "No purchase or invoice", Exception = "ApplicationValidationException")]
    public async Task FN016_02_UTCID02_RequiresConsentBeforeCreatingAnything()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Change(false));
        Assert.Empty(_w.Store.Added);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-016-02", "UTCID04", "B", Pre = "Three consumed members; target limit one", Input = "Downgrade with consent",
        Return = "Purchase accompanied by live-usage warning", Exception = "None")]
    public async Task FN016_02_UTCID04_WarnsWhenUsageExceedsNewQuota()
    {
        var quota = QuotaDefinitionRules.Create("ACTIVE_MEMBERS", "Members", "member", null);
        _w.Store.Target.Quotas.Add(new PlanVersionQuota { PlanVersionId = _w.Store.Target.PlanVersionId, QuotaId = quota.QuotaId, Quota = quota, LimitValue = 1 });

        var result = await Change();

        Assert.Equal((3m, 1m, "USAGE_EXCEEDS_TARGET_QUOTA"), (Assert.Single(result.Warnings).UsageValue, result.Warnings[0].TargetLimit, result.Warnings[0].Code));
    }
}
