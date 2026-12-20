using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;

namespace BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticleRevisionFile;
/// <summary>A file listed by one saved revision of an article, read from the management workspace.</summary>
public sealed record GetArticleRevisionFileQuery(Guid Tenant, Guid ArticleId, Guid RevisionId, Guid FileId) : IQuery<ArticleFileDownload>;
