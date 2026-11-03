using System.Text.Json;
using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Networking.Commands.DeclineBusinessIntroduction;

public sealed record DeclineBusinessIntroductionCommand(Guid CompanyId, Guid IntroductionId) : ICommand<IntroductionView>;
