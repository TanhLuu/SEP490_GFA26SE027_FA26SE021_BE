using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Queries.ResolveContentReader;
public sealed record ResolveContentReaderQuery(Guid TenantId, Guid AccountId) : IRequest<ContentReaderContext>, IInternalCommunityRequest;
