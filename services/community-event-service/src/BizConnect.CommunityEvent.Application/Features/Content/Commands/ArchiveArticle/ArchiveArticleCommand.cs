using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using System.Text.Json;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Commands.ArchiveArticle;
public sealed record ArchiveArticleCommand(Guid TenantId, Guid Id, long Version) : ICommand<ArticleResponse>;
