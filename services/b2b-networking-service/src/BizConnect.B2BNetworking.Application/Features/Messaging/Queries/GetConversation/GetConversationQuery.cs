using MediatR;
using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Messaging.Queries.GetConversation;

public sealed record GetConversationQuery(Guid CompanyId, Guid ConversationId) : IQuery<ConversationView>;
