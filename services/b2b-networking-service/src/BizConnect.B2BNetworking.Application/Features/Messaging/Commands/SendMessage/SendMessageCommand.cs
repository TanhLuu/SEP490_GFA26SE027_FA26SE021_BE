using System.Text.Json;
using BizConnect.B2BNetworking.Domain.Enums;
using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Messaging.Commands.SendMessage;

public sealed record SendMessageCommand(Guid CompanyId, Guid ConversationId, string MessageType, string? Content,
    IReadOnlyList<MessageFileUpload>? Files = null) : ICommand<MessageView>;
