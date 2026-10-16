using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Application.Features.SuspensionFixture;
using Xunit;
namespace BizConnect.CompanyMembership.UnitTests
{
    public sealed class TenantMutationBehaviorTests
    {
        [Fact] public async Task Suspended_tenant_stops_the_write_before_handler_runs()
        {
            var called = false;
            var behavior = new TenantOperationalBehavior<TenantWriteCommand, bool>(new State());
            var error = await Assert.ThrowsAsync<BusinessException>(() => behavior.Handle(new(Guid.NewGuid()), () => {
                called = true; return Task.FromResult(true);
            }, default));
            Assert.Equal("TENANT_NOT_ACTIVE", error.Code); Assert.False(called);
        }
        [Fact] public async Task Reads_still_reach_the_handler_without_a_write_gate()
        {
            var state = new State();
            var result = await new TenantOperationalBehavior<TenantReadQuery, bool>(state)
                .Handle(new(Guid.NewGuid()), () => Task.FromResult(true), default);
            Assert.True(result); Assert.False(state.Called);
        }
        private sealed class State : ITargetTenantValidation
        {
            public bool Called;
            public Task<TargetTenantState> ValidateAsync(Guid tenant, CancellationToken ct) {
                Called = true; return Task.FromResult(TargetTenantState.NOT_ACTIVE);
            }
        }
    }
}
namespace BizConnect.CompanyMembership.Application.Features.SuspensionFixture
{
    public sealed record TenantWriteCommand(Guid TenantId);
    public sealed record TenantReadQuery(Guid TenantId);
}
