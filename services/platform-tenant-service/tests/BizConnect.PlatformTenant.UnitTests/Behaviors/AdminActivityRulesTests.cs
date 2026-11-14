using BizConnect.PlatformTenant.Application.Behaviors;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.DeleteAiProvider;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.DeleteCatalogDefinition;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.UpdatePlan;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Behaviors;

// FN-060-01 Look up activity logs (administrative changes recorded for the log)
/// <summary>Which Super Admin commands reach the platform audit log, and how they are named.</summary>
public sealed class AdminActivityRulesTests
{
    private sealed class FakeLog : IAdminActivityLog
    {
        public List<(string Action, string ResourceType, Guid? ResourceId, Guid? TenantId)> Entries { get; } = [];

        public Task RecordAsync(string action, string resourceType, Guid? resourceId, Guid? tenantId, CancellationToken ct)
        {
            Entries.Add((action, resourceType, resourceId, tenantId));
            return Task.CompletedTask;
        }
    }

    [Fact, UnitCase("FN-060-01", "UTCID03", "N", Pre = "Super Admin command", Input = "UpdatePlanCommand, DeleteCatalogDefinitionCommand (quota), DeleteAiProviderCommand",
        Return = "PlatformPlan_UPDATED with the plan id; PlatformQuota_DELETED; AiProvider_DELETED without id")]
    public void FN060_01_UTCID03_PlatformCatalogueAndAiChangesAreRecorded()
    {
        var plan = Guid.NewGuid();
        Assert.Equal(new AdminActivityEntry("PlatformPlan_UPDATED", "PlatformPlan", plan), AdminActivityRules.Describe(new UpdatePlanCommand(plan, null!), null));
        Assert.Equal("PlatformQuota_DELETED", AdminActivityRules.Describe(new DeleteCatalogDefinitionCommand(plan, false), null)!.Action);
        Assert.Equal(new AdminActivityEntry("AiProvider_DELETED", "AiProvider", null), AdminActivityRules.Describe(new DeleteAiProviderCommand("openai", "c"), null));
    }

    [Fact, UnitCase("FN-060-01", "UTCID04", "A", Pre = "Request that is not an administrative change", Input = "any other request",
        Return = "Not recorded (null)")]
    public void FN060_01_UTCID04_OtherRequestsAreNotRecorded() => Assert.Null(AdminActivityRules.Describe(new object(), null));

    [Fact, UnitCase("FN-060-01", "UTCID07", "N", Pre = "Super Admin updates a platform plan; handler succeeds", Input = "UpdatePlanCommand through the pipeline",
        Return = "Handler response returned; one PlatformPlan_UPDATED row without association")]
    public async Task FN060_01_UTCID07_SuccessfulChangeIsRecordedOnce()
    {
        var log = new FakeLog();
        var plan = Guid.NewGuid();

        var response = await new AdminActivityBehavior<UpdatePlanCommand, string>(log).Handle(new UpdatePlanCommand(plan, null!), delegate { return Task.FromResult("ok"); }, default);

        Assert.Equal("ok", response);
        Assert.Equal(("PlatformPlan_UPDATED", "PlatformPlan", (Guid?)plan, (Guid?)null), Assert.Single(log.Entries));
    }

    [Fact, UnitCase("FN-060-01", "UTCID08", "A", Pre = "Super Admin updates a platform plan; handler fails", Input = "UpdatePlanCommand through the pipeline",
        Return = "Nothing recorded", Exception = "Handler exception passed through")]
    public async Task FN060_01_UTCID08_FailedChangeIsNotRecorded()
    {
        var log = new FakeLog();

        await Assert.ThrowsAsync<InvalidOperationException>(() => new AdminActivityBehavior<UpdatePlanCommand, string>(log)
            .Handle(new UpdatePlanCommand(Guid.NewGuid(), null!), delegate { throw new InvalidOperationException("PLAN_NOT_FOUND"); }, default));

        Assert.Empty(log.Entries);
    }
}
