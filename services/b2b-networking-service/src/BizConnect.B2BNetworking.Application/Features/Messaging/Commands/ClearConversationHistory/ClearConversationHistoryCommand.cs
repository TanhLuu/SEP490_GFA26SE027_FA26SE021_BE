using System.Text.Json;
using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Messaging.Commands.ClearConversationHistory;

public sealed record ClearConversationHistoryCommand(Guid CompanyId, Guid ConversationId, Guid ClientRequestId) : ICommand<ConversationHistoryClearedView>;
