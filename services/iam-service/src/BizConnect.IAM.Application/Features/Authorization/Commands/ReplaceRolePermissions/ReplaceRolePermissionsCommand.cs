using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Authorization.Commands.ReplaceRolePermissions;

public sealed record ReplaceRolePermissionsCommand(Guid RoleId, RolePermissionsRequest Request) : ICommand<RoleView>;
