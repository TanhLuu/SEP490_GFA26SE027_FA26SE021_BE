using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using System.Text.Json;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Commands.PublishArticle;
/// <param name="NotifyMembers">Send members an in-app notice naming the article (default); false publishes quietly.</param>
public sealed record PublishArticleCommand(Guid TenantId, Guid Id, long Version, bool NotifyMembers = true) : ICommand<ArticleResponse>;
