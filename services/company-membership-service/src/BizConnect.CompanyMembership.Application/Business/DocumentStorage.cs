using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Business;
public sealed record StoredDocument(string ObjectKey, string ContentType, string ChecksumSha256);
public sealed record DocumentDownload(byte[] Bytes, string ContentType, string FileName);
public interface IDocumentStorage
{
    Task<StoredDocument> PutAsync(string kind, Guid id, Stream content, string contentType, CancellationToken ct);
    Task<DocumentDownload> ReadAsync(string kind, Guid id, string key, string checksum, string fileName, CancellationToken ct);
    Task DeleteAsync(string kind, Guid id, string key, CancellationToken ct);
}
public sealed record DocumentTypeRequirement(string Code, string Name);
public sealed record RegistrationDocumentChecklist(IReadOnlyList<RegistrationDocumentType> Types,
    IReadOnlyList<DocumentTypeRequirement> MissingTypes, bool IsComplete);
public static class DocumentEvidence
{
    public const int MaximumDocuments = 20;
    public const long MaximumTotalBytes = 50L * 1024 * 1024;
    public static async Task EnsureUploadLimitAsync(ICompanyStore store, IDocumentStorage storage, Guid id, DocumentDownload incoming, CancellationToken ct)
    {
        var docs = await store.ListAsync<BusinessRegistrationDocument>(x => x.RegistrationId == id, ct);
        Rules.Require(docs.Count < MaximumDocuments, 400, "REGISTRATION_DOCUMENT_COUNT_LIMIT");
        long bytes = incoming.Bytes.LongLength;
        foreach (var doc in docs)
        {
            bytes += (await storage.ReadAsync("registration", id, doc.ObjectKey, doc.ChecksumSha256, doc.FileName, ct)).Bytes.LongLength;
            Rules.Require(bytes <= MaximumTotalBytes, 400, "REGISTRATION_DOCUMENT_TOTAL_LIMIT");
        }
        Rules.Require(bytes <= MaximumTotalBytes, 400, "REGISTRATION_DOCUMENT_TOTAL_LIMIT");
    }
    public static async Task<RegistrationDocumentChecklist> ChecklistAsync(ICompanyStore store, Guid id, CancellationToken ct)
    {
        var types = (await store.ListAsync<RegistrationDocumentType>(x => x.Status == ActiveStatus.ACTIVE && x.ForBusiness, ct))
            .OrderByDescending(x => x.IsRequired).ThenBy(x => x.Name).ThenBy(x => x.Code).ToArray();
        var docs = await store.ListAsync<BusinessRegistrationDocument>(x => x.RegistrationId == id, ct);
        var codes = docs.Select(x => x.DocumentType).ToHashSet();
        var required = types.Where(x => x.IsRequired).ToArray();
        var missing = required.Where(x => !codes.Contains(x.Code)).Select(x => new DocumentTypeRequirement(x.Code, x.Name)).ToArray();
        return new(types, missing, missing.Length == 0);
    }
    public static async Task RegistrationAsync(ICompanyStore store, IDocumentStorage storage, Guid id, CancellationToken ct)
    {
        var checklist = await ChecklistAsync(store, id, ct);
        Rules.Require(checklist.IsComplete, 400, "REGISTRATION_DOCUMENTS_REQUIRED");
        var docs = await store.ListAsync<BusinessRegistrationDocument>(x => x.RegistrationId == id, ct);
        foreach (var doc in docs) await storage.ReadAsync("registration", id, doc.ObjectKey, doc.ChecksumSha256, doc.FileName, ct);
    }
}
