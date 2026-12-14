namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
/// <param name="RemovedAt">A reviewed file the association later removed: kept as evidence, no longer part of the request.</param>
public sealed record TenantChangeAttachmentInfo(Guid AttachmentId, string FileName, string ContentType, int Size, DateTimeOffset CreatedAt, bool Submitted, string? DocumentTypeCode = null, string? DocumentTypeName = null, DateTimeOffset? RemovedAt = null);
