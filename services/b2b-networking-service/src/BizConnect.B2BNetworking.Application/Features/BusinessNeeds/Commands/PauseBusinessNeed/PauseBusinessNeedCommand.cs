using System.Text.Json;
using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.PauseBusinessNeed;

public sealed record PauseBusinessNeedCommand(Guid CompanyId, Guid BusinessNeedId, long ExpectedVersion) : ICommand<BusinessNeedView>;
