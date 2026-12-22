using LegalVerificationCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification;
public static class AssociationVerificationRules
{
    public const string StorageKind = "tenant-legal";
    public const string NoticeEvent = "platform.association.verification.v1";
    public const int MaximumDocuments = 20, MaximumFilesPerType = 5, MaximumFileBytes = 5 * 1024 * 1024;
    /// <summary>Every document request gives 14 days.</summary>
    public const int DefaultDueDays = 14;
    /// <summary>The codes that are document types every association must hold now, in the given order.</summary>
    public static string[] RequiredTypes(string[] codes, IReadOnlyList<AssociationDocumentType> catalog) => codes.Where(code => catalog.Any(x => x.Required && x.Code == code)).ToArray();
    public static void Touch(LegalVerificationCase item, DateTimeOffset now)
    {
        item.UpdatedAt = now;
        item.Version++;
    }

    public static void ValidateFile(string name, string mediaType, byte[] content)
    {
        if (content.Length is < 12 or > MaximumFileBytes || string.IsNullOrWhiteSpace(name) || name.Length > 200 || name.Any(char.IsControl))
            throw new ApplicationValidationException("A document must be a file of at most 5 MB.", "LEGAL_DOCUMENT_INVALID");
        var valid = mediaType switch
        {
            "application/pdf" => content.AsSpan(0, 5).SequenceEqual("%PDF-"u8),
            "image/png" => content.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            "image/jpeg" => content[0] == 255 && content[1] == 216 && content[2] == 255,
            _ => false
        };
        if (!valid)
            throw new ApplicationValidationException("Only PDF, PNG and JPEG files are accepted.", "LEGAL_DOCUMENT_INVALID");
    }

    public static ConflictException Stale() => new("The legal dossier changed; reload before saving.", "CONCURRENCY_CONFLICT");
    public static ConflictException Rule(string code) => new(code, code);
    public static string Required(string? value) => Text(value, 5, 1000, "DECISION_REASON_REQUIRED");
    public static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : Text(value, 1, 1000, "DECISION_REASON_INVALID");
    public static string Text(string? value, int min, int max, string code)
    {
        var clean = value?.Trim() ?? "";
        if (clean.Length < min || clean.Length > max || clean.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')))
            throw new ApplicationValidationException("Invalid text.", code);
        return clean;
    }
}
