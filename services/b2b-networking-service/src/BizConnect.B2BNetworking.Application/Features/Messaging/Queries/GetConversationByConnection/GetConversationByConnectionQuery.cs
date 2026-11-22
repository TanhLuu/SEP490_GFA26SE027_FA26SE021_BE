using MediatR;
using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Messaging.Queries.GetConversationByConnection;

public sealed record GetConversationByConnectionQuery(Guid CompanyId, Guid ConnectionId) : IQuery<ConversationView>;
