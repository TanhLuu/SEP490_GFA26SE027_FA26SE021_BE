

namespace BizConnect.PlatformTenant.Domain.Entities;

/// <summary>Evidence attached to a change request (stored in the database, like support attachments).</summary>
/// <summary>Evidence attached to a change request (stored in the database, like support attachments).</summary>
public sealed class TenantChangeAttachment
{
    public Guid AttachmentId { get; set; }
    public Guid RequestId { get; set; }
    public Guid UploadedByAccountId { get; set; }
    /// <summary>The association document type (Super Admin catalog) this file proves; null on attachments made before types existed.</summary>
    public string? DocumentTypeCode { get; set; }
    public string? DocumentTypeName { get; set; }
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public string ObjectKey { get; set; } = "";
    public string ChecksumSha256 { get; set; } = "";
    public int Size { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    /// <summary>Set when the association removes a file the platform already reviewed; the file stays as evidence of that round.</summary>
    public DateTimeOffset? RemovedAt { get; set; }
}
