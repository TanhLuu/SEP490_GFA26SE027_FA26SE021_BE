using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

public sealed class KnowledgeDocumentCategory : IVersionedEntity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public ActiveStatus Status { get; set; }
    public int DisplayOrder { get; set; }
    public long Version { get; set; }
}

public sealed class AssociationKnowledgeDocument : IVersionedEntity
{
    public Guid DocumentId { get; set; }
    public Guid TenantId { get; set; }
    public string Title { get; set; } = "";
    public string Category { get; set; } = "";
    public string OriginalFileName { get; set; } = "";
    public string? DetectedFileType { get; set; }
    public int CharacterCount { get; set; }
    public int? PageCount { get; set; }
    public int SourceVersion { get; set; }
    public string Status { get; set; } = "";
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
