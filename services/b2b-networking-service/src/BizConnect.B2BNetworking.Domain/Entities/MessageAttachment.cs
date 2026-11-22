
namespace BizConnect.B2BNetworking.Domain.Entities;

public sealed class MessageAttachment
{
    public Guid MessageAttachmentId { get; set; }
    public Guid MessageId { get; set; }
    public string FileName { get; set; } = "";
    public string ObjectKey { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long FileSizeBytes { get; set; }
    public string ChecksumSha256 { get; set; } = "";
}
