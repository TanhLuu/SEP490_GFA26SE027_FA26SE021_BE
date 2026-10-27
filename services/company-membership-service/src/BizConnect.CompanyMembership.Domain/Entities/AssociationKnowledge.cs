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
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public bool HasOriginalFile => OriginalFileContent is not null;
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

public sealed class AssociationAiPolicy : IVersionedEntity
{
    public string ScopeKey { get; set; } = "";
    public Guid? TenantId { get; set; }
    public string Disclaimer { get; set; } = "";
    public string NoEvidenceMessage { get; set; } = "";
    public DateTimeOffset UpdatedAt { get; set; }
    public long Version { get; set; }
}
