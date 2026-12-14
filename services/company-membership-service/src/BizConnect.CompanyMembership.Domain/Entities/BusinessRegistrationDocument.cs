namespace BizConnect.CompanyMembership.Domain.Entities;

public sealed class BusinessRegistrationDocument
{
    public Guid DocumentId { get; set; }
    public Guid RegistrationId { get; set; }
    public string DocumentType { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string ObjectKey { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public string ChecksumSha256 { get; set; } = string.Empty;
    /// <summary>Removed from the current dossier but retained as evidence of a previous submission.</summary>
    public DateTimeOffset? RemovedAt { get; set; }
    public DateTimeOffset UploadedAt { get; set; }
}
