using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Behaviors;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using MediatR;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;
public sealed class TenantMutationTests
{
    private sealed record TenantWrite(Guid TenantId) : IRequest<int>, ITenantMutation;
    private sealed record TenantRead(Guid TenantId) : IRequest<int>;
    private sealed record OptionalTenantWrite(Guid? TenantId) : IRequest<int>, IOptionalTenantMutation;
    private sealed class Guard : ITenantActivityGuard
    {
        public Guid? CheckedTenant;
        public Task EnsureTenantAsync(Guid tenant, CancellationToken ct)
        {
            CheckedTenant = tenant;
            return Task.CompletedTask;
        }
    }

    [Fact, Trait("Category", "CleanupRegression")]
    public async Task Typed_mutation_is_checked_without_a_command_suffix()
    {
        var tenant = Guid.NewGuid();
        var guard = new Guard();
        var behavior = new TenantActivityBehavior<TenantWrite, int>(Who.Actor(Who.Association(tenant)), guard);
        Assert.Equal(1, await behavior.Handle(new(tenant), () => Task.FromResult(1), default));
        Assert.Equal(tenant, guard.CheckedTenant);
    }

    [Fact, Trait("Category", "CleanupRegression")]
    public async Task Tenant_read_does_not_gain_a_mutation_gate()
    {
        var tenant = Guid.NewGuid();
        var guard = new Guard();
        var behavior = new TenantActivityBehavior<TenantRead, int>(Who.Actor(Who.Association(tenant)), guard);
        Assert.Equal(2, await behavior.Handle(new(tenant), () => Task.FromResult(2), default));
        Assert.Null(guard.CheckedTenant);
    }

    [Fact, Trait("Category", "CleanupRegression")]
    public void Previously_guarded_commands_keep_the_tenant_contract()
    {
        var commands = typeof(BizConnect.BillingPayment.Application.DependencyInjection).Assembly.GetTypes().Where(type => type.Name.EndsWith("Command", StringComparison.Ordinal) && (type.GetProperty("TenantId")?.PropertyType == typeof(Guid) || type.GetProperty("TenantId")?.PropertyType == typeof(Guid? ))).ToArray();
        Assert.NotEmpty(commands);
        Assert.All(commands, type => Assert.True(typeof(ITenantMutation).IsAssignableFrom(type) || typeof(IOptionalTenantMutation).IsAssignableFrom(type), type.FullName));
    }

    [Fact, Trait("Category", "CleanupRegression")]
    public async Task Nullable_merchant_scope_keeps_the_association_guard()
    {
        var tenant = Guid.NewGuid();
        var guard = new Guard();
        var behavior = new TenantActivityBehavior<OptionalTenantWrite, int>(Who.Actor(Who.Association(tenant)), guard);
        await behavior.Handle(new(tenant), () => Task.FromResult(1), default);
        Assert.Equal(tenant, guard.CheckedTenant);
        guard.CheckedTenant = null;
        await behavior.Handle(new(null), () => Task.FromResult(1), default);
        Assert.Null(guard.CheckedTenant);
    }
}
