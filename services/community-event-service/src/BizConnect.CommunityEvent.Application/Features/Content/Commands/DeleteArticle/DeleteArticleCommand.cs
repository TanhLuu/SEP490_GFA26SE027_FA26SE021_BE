using BizConnect.CommunityEvent.Application.Abstractions.Messaging;

namespace BizConnect.CommunityEvent.Application.Features.Content.Commands.DeleteArticle;
/// <summary>Only a draft can be deleted.</summary>
public sealed record DeleteArticleCommand(Guid Tenant, Guid ArticleId, long Version) : ICommand;
