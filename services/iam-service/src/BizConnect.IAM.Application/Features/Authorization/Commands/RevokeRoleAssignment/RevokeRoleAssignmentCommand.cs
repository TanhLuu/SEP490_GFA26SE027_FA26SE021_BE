using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Authorization.Commands.RevokeRoleAssignment;

public sealed record RevokeRoleAssignmentCommand(Guid AssignmentId, RevokeRoleRequest Request) : ICommand<AssignmentView>;
