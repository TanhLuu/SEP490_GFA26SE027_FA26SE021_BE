using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticle;
public sealed record GetArticleQuery(Guid TenantId, Guid Id) : IQuery<ArticleResponse>;
