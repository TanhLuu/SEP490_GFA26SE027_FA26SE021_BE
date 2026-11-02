using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Commands.CreateArticle;
public sealed record CreateArticleCommand(Guid TenantId, ArticleWriteRequest Request) : ICommand<ArticleResponse>;
