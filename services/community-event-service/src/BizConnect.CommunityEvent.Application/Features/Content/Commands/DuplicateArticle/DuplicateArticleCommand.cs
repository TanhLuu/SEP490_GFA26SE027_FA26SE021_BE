using BizConnect.CommunityEvent.Application.Abstractions.Messaging;

namespace BizConnect.CommunityEvent.Application.Features.Content.Commands.DuplicateArticle;
/// <summary>A new draft with the content of an article in any state; the source article is unchanged.</summary>
public sealed record DuplicateArticleCommand(Guid TenantId, Guid ArticleId) : ICommand<ArticleResponse>;
