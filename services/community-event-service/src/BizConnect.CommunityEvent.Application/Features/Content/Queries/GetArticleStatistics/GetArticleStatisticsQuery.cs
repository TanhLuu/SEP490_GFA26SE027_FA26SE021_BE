using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;

namespace BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticleStatistics;
public sealed record GetArticleStatisticsQuery(Guid Tenant, Guid ArticleId) : IQuery<ArticleStatistics>;
