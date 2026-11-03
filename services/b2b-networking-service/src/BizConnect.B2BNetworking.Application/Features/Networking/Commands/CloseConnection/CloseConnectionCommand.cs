using System.Text.Json;
using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Networking.Commands.CloseConnection;

public sealed record CloseConnectionCommand(Guid CompanyId, Guid ConnectionId, long ExpectedVersion) : ICommand<ConnectionView>;
