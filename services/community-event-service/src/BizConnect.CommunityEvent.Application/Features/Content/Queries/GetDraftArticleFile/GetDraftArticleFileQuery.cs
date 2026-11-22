using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;

namespace BizConnect.CommunityEvent.Application.Features.Content.Queries.GetDraftArticleFile;
/// <summary>A file the caller uploaded and has not attached to a saved article yet.</summary>
public sealed record GetDraftArticleFileQuery(Guid Tenant, Guid FileId) : IQuery<ArticleFileDownload>;
