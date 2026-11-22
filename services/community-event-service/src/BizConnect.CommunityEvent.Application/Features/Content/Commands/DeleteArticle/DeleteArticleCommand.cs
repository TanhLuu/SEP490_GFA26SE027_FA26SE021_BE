using BizConnect.CommunityEvent.Application.Abstractions.Messaging;

namespace BizConnect.CommunityEvent.Application.Features.Content.Commands.DeleteArticle;
/// <summary>
/// Deletes an article in any state with its media, reads and revisions. Uploaded files stay: a copy may share them,
/// and a pending announcement for a deleted article stops on its own.
/// </summary>
public sealed record DeleteArticleCommand(Guid Tenant, Guid ArticleId, long Version) : ICommand;
