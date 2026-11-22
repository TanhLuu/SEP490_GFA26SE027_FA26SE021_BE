using BizConnect.IAM.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authentication.Commands.LogoutAll;

public sealed record LogoutAllCommand(Guid AccountId) : ICommand<Unit>;
