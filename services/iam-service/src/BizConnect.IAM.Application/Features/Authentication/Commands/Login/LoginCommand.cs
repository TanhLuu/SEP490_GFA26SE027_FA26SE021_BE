using System.Net;
using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Authentication.Commands.Login;

public sealed record LoginCommand(LoginRequest Request, IPAddress? IpAddress) : ICommand<LoginResult>;
