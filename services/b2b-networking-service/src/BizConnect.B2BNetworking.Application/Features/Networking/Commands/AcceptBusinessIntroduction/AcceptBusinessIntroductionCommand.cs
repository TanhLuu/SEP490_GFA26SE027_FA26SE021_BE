using System.Text.Json;
using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Networking.Commands.AcceptBusinessIntroduction;

public sealed record AcceptBusinessIntroductionCommand(Guid CompanyId, Guid IntroductionId) : ICommand<IntroductionView>;
