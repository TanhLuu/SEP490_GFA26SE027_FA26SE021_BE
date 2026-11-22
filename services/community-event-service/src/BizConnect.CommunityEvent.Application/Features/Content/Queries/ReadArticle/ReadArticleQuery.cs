using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Queries.ReadArticle;
public sealed record ReadArticleQuery(Guid Tenant, Guid Id, bool Management, bool Anonymous) : IRequest<Article>, IInternalCommunityRequest;
