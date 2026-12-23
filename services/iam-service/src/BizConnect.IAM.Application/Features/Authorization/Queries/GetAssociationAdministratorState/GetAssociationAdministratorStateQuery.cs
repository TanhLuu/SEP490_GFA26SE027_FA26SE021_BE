using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.GetAssociationAdministratorState;

/// <summary>Whether an association's administrator can sign in and already holds the association's administrator grant.
/// Platform asks before it restores or reopens an association.</summary>
public sealed record GetAssociationAdministratorStateQuery(Guid TenantId, Guid AccountId) : IQuery<AssociationAdministratorState>;

/// <param name="CanSignIn">The account is active and its email is confirmed.</param>
/// <param name="Granted">Some active account administers the association.</param>
public sealed record AssociationAdministratorState(Guid TenantId, Guid AccountId, bool Exists, bool CanSignIn, bool Granted);
