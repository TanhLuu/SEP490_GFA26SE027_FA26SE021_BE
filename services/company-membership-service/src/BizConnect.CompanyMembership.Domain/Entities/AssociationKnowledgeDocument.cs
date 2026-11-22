using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Domain.Entities;

public sealed class AssociationKnowledgeDocument : IVersionedEntity
{
    public Guid DocumentId { get; set; }
    public Guid TenantId { get; set; }
    public string Title { get; set; } = "";
    public string OriginalFileName { get; set; } = "";
    [System.Text.Json.Serialization.JsonIgnore]
    public byte[]? OriginalFileContent { get; set; }
    public string? DetectedFileType { get; set; }
    public int CharacterCount { get; set; }
    public int? PageCount { get; set; }
    public int SourceVersion { get; set; }
    public KnowledgeDocumentStatus Status { get; set; }
    public string? FailureCode { get; set; }
    public Guid UploadedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public long Version { get; set; }
}
