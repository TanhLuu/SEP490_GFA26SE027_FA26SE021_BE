using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Authorization.Commands.UpdateRole;

public sealed record UpdateRoleCommand(Guid RoleId, UpdateRoleRequest Request) : ICommand<RoleView>;
