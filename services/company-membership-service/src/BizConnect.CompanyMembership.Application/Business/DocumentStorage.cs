using BizConnect.CompanyMembership.Domain.Entities;
namespace BizConnect.CompanyMembership.Application.Business;
public sealed record StoredDocument(string ObjectKey, string ContentType, string ChecksumSha256);
public sealed record DocumentDownload(byte[] Bytes, string ContentType, string FileName);
public interface IDocumentStorage
{
    Task<StoredDocument> PutAsync(string kind, Guid id, Stream content, string contentType, CancellationToken ct);
    Task<DocumentDownload> ReadAsync(string kind, Guid id, string key, string checksum, string fileName, CancellationToken ct);
    Task DeleteAsync(string kind, Guid id, string key, CancellationToken ct);
}
public static class DocumentEvidence
{
    public const string RequiredLegalType = "BUSINESS_REGISTRATION_CERTIFICATE";
    public static async Task RegistrationAsync(ICompanyStore store, IDocumentStorage storage, Guid id, CancellationToken ct)
    {
        var docs = await store.ListAsync<BusinessRegistrationDocument>(x => x.RegistrationId == id, ct);
        Rules.Require(docs.Any(x => x.DocumentType == RequiredLegalType), 400, "BUSINESS_REGISTRATION_CERTIFICATE_REQUIRED");
        foreach (var doc in docs) await storage.ReadAsync("registration", id, doc.ObjectKey, doc.ChecksumSha256, doc.FileName, ct);
    }
    public static async Task MembershipAsync(IDocumentStorage storage, Guid id, IReadOnlyList<MembershipApplicationDocument> docs, CancellationToken ct)
    { foreach (var doc in docs) await storage.ReadAsync("membership", id, doc.ObjectKey, doc.ChecksumSha256, doc.FileName, ct); }
}
