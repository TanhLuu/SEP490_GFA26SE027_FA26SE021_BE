using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Authentication.Commands.RefreshSession;

public sealed record RefreshSessionCommand(RefreshRequest Request) : ICommand<TokenPair>;
