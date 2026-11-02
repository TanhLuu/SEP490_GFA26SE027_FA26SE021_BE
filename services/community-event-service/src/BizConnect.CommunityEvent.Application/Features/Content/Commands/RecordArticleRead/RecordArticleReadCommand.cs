using BizConnect.CommunityEvent.Application.Abstractions.Messaging;

namespace BizConnect.CommunityEvent.Application.Features.Content.Commands.RecordArticleRead;
/// <summary>Records that the signed-in reader opened the article; repeated reads keep one row.</summary>
public sealed record RecordArticleReadCommand(Guid Tenant, Guid ArticleId) : ICommand;
