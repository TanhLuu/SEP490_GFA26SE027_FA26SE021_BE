using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Authorization.Commands.PlatformTenantAccess;

/// <summary>Platform prepares, activates, revokes or releases an association administrator. Stored as Inbox evidence.
/// RELEASE ends a setup cancelled before activation and gives the administrator's email back.</summary>
public sealed record PlatformTenantAccessCommand(Guid CommandId, Guid AccountId, Guid TenantId, long LifecycleVersion, string Action)
    : ICommand<PlatformTenantAccessResult>;
public sealed record PlatformTenantAccessResult(string State, bool AlreadyApplied);
