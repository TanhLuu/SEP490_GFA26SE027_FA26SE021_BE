namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class SupportMessage
{
    public Guid MessageId { get; set; }
    public Guid SupportRequestId { get; set; }
    public Guid? AuthorAccountId { get; set; }
    public string AuthorRole { get; set; } = "SYSTEM";
    public string Kind { get; set; } = "REPLY";
    public string Body { get; set; } = "";
    public Guid? ClientRequestId { get; set; }
    public string? InputHash { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class SupportAttachment
{
    public Guid AttachmentId { get; set; }
    public Guid SupportRequestId { get; set; }
    public Guid? MessageId { get; set; }
    public Guid UploadedByAccountId { get; set; }
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public byte[] Content { get; set; } = [];
    public DateTimeOffset CreatedAt { get; set; }
}
