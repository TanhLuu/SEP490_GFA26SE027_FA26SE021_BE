using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;

namespace BizConnect.CommunityEvent.Application.Features.Content.Queries.GetPublicArticle;
/// <summary>A published public article for an anonymous visitor.</summary>
public sealed record GetPublicArticleQuery(Guid Tenant, Guid ArticleId) : IQuery<ArticleResponse>;
