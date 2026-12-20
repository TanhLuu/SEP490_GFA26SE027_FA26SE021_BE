using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;

namespace BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticleRevisions;
public sealed record GetArticleRevisionsQuery(Guid Tenant, Guid ArticleId, int Page) : IQuery<PageResult<ArticleRevisionSummary>>;
