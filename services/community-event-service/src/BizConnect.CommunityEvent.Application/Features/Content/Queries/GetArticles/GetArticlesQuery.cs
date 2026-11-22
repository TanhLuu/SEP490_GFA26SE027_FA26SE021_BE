using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticles;
public sealed record GetArticlesQuery(Guid TenantId, ContentQuery Query) : IQuery<PageResult<ArticleSummary>>;
