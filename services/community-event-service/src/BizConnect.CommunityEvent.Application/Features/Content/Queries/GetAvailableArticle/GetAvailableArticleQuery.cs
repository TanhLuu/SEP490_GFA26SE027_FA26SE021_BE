using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Queries.GetAvailableArticle;
public sealed record GetAvailableArticleQuery(Guid TenantId, Guid Id) : IQuery<ArticleResponse>;
