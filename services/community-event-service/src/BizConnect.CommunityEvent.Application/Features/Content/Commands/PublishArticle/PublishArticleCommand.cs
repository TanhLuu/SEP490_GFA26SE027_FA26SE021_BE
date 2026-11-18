using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using System.Text.Json;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Commands.PublishArticle;
public sealed record PublishArticleCommand(Guid TenantId, Guid Id, long Version) : ICommand<ArticleResponse>;
