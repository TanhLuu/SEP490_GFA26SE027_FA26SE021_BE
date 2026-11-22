using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Authorization.Commands.CompanyOwnerAccess;

/// <summary>Company-Membership approved a company: grant its owner the BUSINESS_OWNER role. Stored as Inbox evidence.</summary>
public sealed record CompanyOwnerAccessCommand(Guid CommandId, Guid AccountId, Guid CompanyId,
    long LifecycleVersion, string Action) : ICommand<CompanyOwnerAccessResult>;
public sealed record CompanyOwnerAccessResult(string State, bool AlreadyApplied, Guid? AssignmentId);
