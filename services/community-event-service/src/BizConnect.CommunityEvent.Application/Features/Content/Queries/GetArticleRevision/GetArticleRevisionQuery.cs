using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;

namespace BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticleRevision;
public sealed record GetArticleRevisionQuery(Guid Tenant, Guid ArticleId, Guid RevisionId) : IQuery<ArticleRevisionView>;
