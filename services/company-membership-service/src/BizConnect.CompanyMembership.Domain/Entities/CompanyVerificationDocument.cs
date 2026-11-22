
namespace BizConnect.CompanyMembership.Domain.Entities;

public sealed class CompanyVerificationDocument
{
    public Guid DocumentId { get; set; }
    public Guid CaseId { get; set; }
    public string DocumentType { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string ObjectKey { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public string ChecksumSha256 { get; set; } = string.Empty;
    public DateTimeOffset UploadedAt { get; set; }
}
