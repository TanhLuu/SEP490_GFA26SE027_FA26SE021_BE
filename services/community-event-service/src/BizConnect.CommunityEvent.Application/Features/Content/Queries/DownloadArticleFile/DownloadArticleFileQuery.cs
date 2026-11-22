using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;

namespace BizConnect.CommunityEvent.Application.Features.Content.Queries.DownloadArticleFile;
/// <summary>Management is the staff workspace; Anonymous is the public article page; otherwise a signed-in reader.</summary>
public sealed record DownloadArticleFileQuery(Guid Tenant, Guid ArticleId, Guid FileId, bool Management, bool Anonymous) : IQuery<ArticleFileDownload>;
