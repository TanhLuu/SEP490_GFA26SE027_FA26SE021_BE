using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Behaviors;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Behaviors;

// FN-030-02 Suspend, restore or terminate a member (AA)
public sealed class TenantOperationalBehaviorTests
{
    private sealed record Mutation(Guid TenantId) : ITenantMutation;
    private sealed record Read(Guid TenantId);

    [Fact, UnitCase("FN-030-02", "UTCID01", "A", Pre = "Tenant inactive", Input = "Tenant mutation",
        Return = "Handler not invoked", Exception = "BusinessException:409")]
    public async Task FN030_02_UTCID01_InactiveTenantBlocksMutation()
    {
        var tenants = new FakeTenantValidation
        {
            State = TargetTenantState.NOT_ACTIVE
        };
        var handled = false;

        var error = await Assert.ThrowsAsync<BusinessException>(() => new TenantOperationalBehavior<Mutation, int>(tenants).Handle(new(TestData.TenantId), () =>
        {
            handled = true;
            return Task.FromResult(1);
        }, default));

        Assert.Equal(409, error.Status);
        Assert.False(handled);
        Assert.Equal(TestData.TenantId, Assert.Single(tenants.Checked));
    }

    [Fact, UnitCase("FN-030-02", "UTCID02", "N", Pre = "Tenant inactive", Input = "Read query",
        Return = "Read result without mutation gate", Exception = "None")]
    public async Task FN030_02_UTCID02_ReadPassesThrough()
    {
        var tenants = new FakeTenantValidation
        {
            State = TargetTenantState.NOT_ACTIVE
        };

        Assert.Equal(7, await new TenantOperationalBehavior<Read, int>(tenants).Handle(new(TestData.TenantId), () => Task.FromResult(7), default));
        Assert.Empty(tenants.Checked);
    }
}
