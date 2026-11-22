using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.GetRole;

public sealed record GetRoleQuery(Guid RoleId) : IQuery<RoleView>;
