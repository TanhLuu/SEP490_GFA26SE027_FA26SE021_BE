

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class SupportAttachment
{
    public Guid AttachmentId { get; set; }
    public Guid SupportRequestId { get; set; }
    public Guid? MessageId { get; set; }
    public Guid UploadedByAccountId { get; set; }
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public string ObjectKey { get; set; } = "";
    public string ChecksumSha256 { get; set; } = "";
    public int Size { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
