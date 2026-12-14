

namespace BizConnect.PlatformTenant.Domain.Entities;

/// <summary>One uploaded file. Type code, name and requirement are copied when uploaded, so later catalog edits keep the history.</summary>
/// <summary>One uploaded file. Type code, name and requirement are copied when uploaded, so later catalog edits keep the history.</summary>
public sealed class AssociationVerificationDocument
{
    public Guid DocumentId { get; set; }
    public Guid VerificationId { get; set; }
    public string DocumentTypeCode { get; set; } = "";
    public string DocumentTypeName { get; set; } = "";
    public bool Required { get; set; }
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public string ObjectKey { get; set; } = "";
    public string ChecksumSha256 { get; set; } = "";
    public int Size { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public Guid UploadedByAccountId { get; set; }
    public DateTimeOffset UploadedAt { get; set; }
    /// <summary>Set when the association removes a file the platform already reviewed; the file stays as evidence of that round.</summary>
    public DateTimeOffset? RemovedAt { get; set; }
}
