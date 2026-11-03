namespace BizConnect.PlatformTenant.Application.Features.SupportRequests;
public sealed record SupportMessageView(Guid MessageId, Guid? AuthorAccountId, string AuthorRole, string Kind, string Body, DateTimeOffset CreatedAt, IReadOnlyList<SupportAttachmentView> Attachments);
