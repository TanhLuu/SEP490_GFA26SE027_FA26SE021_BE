using BizConnect.PlatformTenant.Domain.Common;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class AssociationRegistrationDocument
{
    private AssociationRegistrationDocument()
    {
    }

    internal AssociationRegistrationDocument(
        Guid associationRegistrationId,
        string? documentType,
        string? fileName,
        string? objectKey,
        string? mimeType,
        string? checksum,
        Guid uploadedByAccountId,
        DateTimeOffset createdAt)
    {
        Guard.NotEmpty(associationRegistrationId, nameof(AssociationRegistrationId));
        Guard.NotEmpty(uploadedByAccountId, nameof(UploadedByAccountId));
        AssociationRegistrationDocumentId = Guid.NewGuid();
        AssociationRegistrationId = associationRegistrationId;
        DocumentType = Guard.Required(documentType, 50, nameof(DocumentType));
        FileName = Guard.Required(fileName, 255, nameof(FileName));
        ObjectKey = Guard.Required(objectKey, 500, nameof(ObjectKey));
        MimeType = Guard.Optional(mimeType, 120, nameof(MimeType));
        Checksum = Guard.Optional(checksum, 128, nameof(Checksum));
        UploadedByAccountId = uploadedByAccountId;
        CreatedAt = createdAt.ToUniversalTime();
    }

    public Guid AssociationRegistrationDocumentId { get; private set; }

    public Guid AssociationRegistrationId { get; private set; }

    public string DocumentType { get; private set; } = string.Empty;

    public string FileName { get; private set; } = string.Empty;

    public string ObjectKey { get; private set; } = string.Empty;

    public string? MimeType { get; private set; }

    public string? Checksum { get; private set; }

    public Guid UploadedByAccountId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public AssociationRegistration Registration { get; private set; } = null!;
}
