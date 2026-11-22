namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
public sealed record TenantChangeAttachmentInfo(Guid AttachmentId, string FileName, string ContentType, int Size, DateTimeOffset CreatedAt, bool Submitted, string? DocumentTypeCode = null, string? DocumentTypeName = null);
