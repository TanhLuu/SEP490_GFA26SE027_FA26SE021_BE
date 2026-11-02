using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;

namespace BizConnect.CommunityEvent.Application.Features.Content.Commands.RestoreArticle;
/// <summary>Turns an archived article back into a draft; Version is the version the editor saw.</summary>
public sealed record RestoreArticleCommand(Guid Tenant, Guid ArticleId, long Version) : ICommand<ArticleResponse>;
