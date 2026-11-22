using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.GetAssociationAdmins;

/// <summary>Account ids of an association's current administrators (at most 1000); no profile data.</summary>
public sealed record GetAssociationAdminsQuery(Guid TenantId) : IQuery<Guid[]>;
