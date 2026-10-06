using BizConnect.IAM.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authentication.Commands.Logout;

public sealed record LogoutCommand(Guid AccountId, Guid SessionId) : ICommand<Unit>;
