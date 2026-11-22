using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Commands.UpdateArticle;
public sealed record UpdateArticleCommand(Guid TenantId, Guid Id, ArticleUpdateRequest Request) : ICommand<ArticleResponse>;
