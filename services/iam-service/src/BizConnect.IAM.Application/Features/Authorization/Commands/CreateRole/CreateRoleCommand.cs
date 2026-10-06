using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Authorization.Commands.CreateRole;

public sealed record CreateRoleCommand(CreateRoleRequest Request) : ICommand<RoleView>;
