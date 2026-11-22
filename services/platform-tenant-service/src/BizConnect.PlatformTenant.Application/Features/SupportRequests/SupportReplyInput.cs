namespace BizConnect.PlatformTenant.Application.Features.SupportRequests;
public sealed record SupportReplyInput(Guid ClientRequestId, long Version, string Body, IReadOnlyList<Guid>? AttachmentIds = null);
