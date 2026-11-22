using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Administration.Commands.ProvisionAdministrator;

/// <summary>Platform asks IAM to create the first administrator account of an association; CommandId makes it idempotent.</summary>
public sealed record ProvisionAdministratorCommand(Guid CommandId, Guid TenantId, Guid CreatedByAccountId, string Email, string DisplayName)
    : ICommand<ProvisionAdministratorResult>;
public sealed record ProvisionAdministratorResult(Guid AccountId, bool EmailAccepted);
