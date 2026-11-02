using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Queries.GetAvailableArticles;
public sealed record GetAvailableArticlesQuery(Guid TenantId, ContentQuery Query) : IQuery<PageResult<ArticleSummary>>;
