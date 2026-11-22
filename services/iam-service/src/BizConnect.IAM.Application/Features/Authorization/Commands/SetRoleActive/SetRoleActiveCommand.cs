using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Authorization.Commands.SetRoleActive;

public sealed record SetRoleActiveCommand(Guid RoleId, VersionRequest Request, bool Active) : ICommand<RoleView>;
