namespace BizConnect.PlatformTenant.Application.Features.SupportRequests;
public sealed record SupportAttachmentFile(string FileName, string ContentType, byte[] Content);
