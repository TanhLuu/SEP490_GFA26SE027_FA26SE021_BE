using System.Text.Json;
using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Networking.Commands.AcceptConnection;

public sealed record AcceptConnectionCommand(Guid CompanyId, Guid ConnectionId, long ExpectedVersion) : ICommand<ConnectionView>;
