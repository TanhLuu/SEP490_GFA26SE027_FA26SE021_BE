namespace BizConnect.CompanyMembership.Domain.Entities;

public sealed class MembershipApplicationDocument
{
    public Guid DocumentId { get; set; }
    public Guid ApplicationId { get; set; }
    public Guid? ApplicationRequirementId { get; set; }
    public string DocumentType { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string ObjectKey { get; set; } = string.Empty;
    public string ChecksumSha256 { get; set; } = string.Empty;
    public DateTimeOffset UploadedAt { get; set; }
}
