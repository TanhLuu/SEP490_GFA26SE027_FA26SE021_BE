using System.Text.Json;
using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.ChangeBusinessNeedExpiry;

public sealed record ChangeBusinessNeedExpiryCommand(Guid CompanyId, Guid BusinessNeedId, long ExpectedVersion, DateTimeOffset? ExpiresAt) : ICommand<BusinessNeedView>;
