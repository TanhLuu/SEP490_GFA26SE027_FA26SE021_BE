using MediatR;
using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Messaging.Queries.GetUnreadMessageCount;

public sealed record GetUnreadMessageCountQuery(Guid CompanyId) : IQuery<UnreadCountView>;
