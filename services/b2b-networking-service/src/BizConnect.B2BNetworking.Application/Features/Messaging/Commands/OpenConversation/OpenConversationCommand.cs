using System.Text.Json;
using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Messaging.Commands.OpenConversation;

public sealed record OpenConversationCommand(Guid CompanyId, Guid ConnectionId) : ICommand<ConversationView>;
