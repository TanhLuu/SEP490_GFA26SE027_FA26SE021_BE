using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;

namespace BizConnect.CommunityEvent.Application.Features.Content.Commands.UploadArticleFile;
public sealed record UploadArticleFileCommand(Guid Tenant, string FileName, string MediaType, byte[] Content) : ICommand<ArticleFileView>;
