using System.Text.Json;
using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.ActivateBusinessNeed;

public sealed record ActivateBusinessNeedCommand(Guid CompanyId, Guid BusinessNeedId, long ExpectedVersion) : ICommand<BusinessNeedView>;
