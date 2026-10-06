using BizConnect.IAM.Application;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Authorization.Commands.ReplaceRolePermissions;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.IAM.UnitTests;

public sealed class MediatRSmokeTests
{
    private sealed class NoRelationship : IScopeRelationshipValidator
    {
        public Task<bool> IsUnitWithinTenantAsync(Guid unit, Guid tenant, CancellationToken ct) => Task.FromResult(false);
    }

    [Fact]
    public async Task AddApplication_RegistersMediatR_AndDispatchesCommandToHandler()
    {
        var role = new Role
        {
            RoleId = Guid.NewGuid(),
            Code = "CUSTOM_TEST",
            Name = "Custom Test",
            RoleType = RoleType.CUSTOM,
            OwnerScopeType = OwnerScopeType.TENANT,
            OwnerScopeId = Guid.NewGuid(),
            Version = 1,
            Status = RoleStatus.ACTIVE
        };

        var store = new DelegationStore(role, Array.Empty<PermissionView>());
        var accounts = new NoAccountWrites();
        var authorization = new OwnedPermissions("iam.roles.read", "iam.roles.manage", "iam.role_permissions.manage", "iam.accounts.manage");
        var actor = new TestActor(Guid.NewGuid(), Guid.NewGuid());

        var services = new ServiceCollection();
        services.AddApplication();
        services.AddSingleton<IAuthorizationStore>(store);
        services.AddSingleton<IAccountLifecycleStore>(accounts);
        services.AddSingleton<IScopedAuthorizationService>(authorization);
        services.AddSingleton<ICurrentAccount>(actor);
        services.AddSingleton<IScopeRelationshipValidator>(new NoRelationship());
        services.AddSingleton<TimeProvider>(new FixedClock());

        var provider = services.BuildServiceProvider();
        var mediator = provider.GetRequiredService<IMediator>();
        Assert.NotNull(mediator);

        var command = new ReplaceRolePermissionsCommand(role.RoleId, new()
        {
            Version = role.Version,
            PermissionCodes = new() { "iam.role_assignments.manage" }
        });

        // Handler dispatches through MediatR to ReplaceRolePermissionsCommandHandler
        // and invokes RoleManagementService.ReplacePermissionsAsync which validates authority and throws FORBIDDEN
        var ex = await Assert.ThrowsAsync<IamException>(() => mediator.Send(command));
        Assert.Equal("INVALID_PERMISSIONS", ex.Code);
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 10, 1, 0, 0, 0, TimeSpan.Zero);
    }
}
