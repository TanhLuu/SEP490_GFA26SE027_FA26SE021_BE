using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Authorization.Commands.GrantRole;

public sealed record GrantRoleCommand(GrantRoleRequest Request) : ICommand<AssignmentView>;
