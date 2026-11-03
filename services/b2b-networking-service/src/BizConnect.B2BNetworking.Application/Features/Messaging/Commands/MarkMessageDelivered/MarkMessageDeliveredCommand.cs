using System.Text.Json;
using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Messaging.Commands.MarkMessageDelivered;

public sealed record MarkMessageDeliveredCommand(Guid CompanyId, Guid ConversationId, Guid MessageId) : ICommand<ReceiptView>;
