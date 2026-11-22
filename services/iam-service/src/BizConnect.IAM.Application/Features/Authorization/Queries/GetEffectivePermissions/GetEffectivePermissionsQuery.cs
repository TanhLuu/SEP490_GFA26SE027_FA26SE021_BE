using BizConnect.IAM.Application.Abstractions.Messaging;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.GetEffectivePermissions;

public sealed record GetEffectivePermissionsQuery(ScopeType ScopeType, Guid? ScopeId) : IQuery<EffectivePermissions>;
