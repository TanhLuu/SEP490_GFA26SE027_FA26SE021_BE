using System.Collections.Concurrent;
using System.Security.Cryptography;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
namespace BizConnect.CompanyMembership.IntegrationTests;
internal sealed class TestDocuments : IDocumentStorage
{
    internal static TestDocuments Shared { get; } = new();
    private readonly ConcurrentDictionary<string, byte[]> files = new();
    public async Task<StoredDocument> PutAsync(string kind, Guid id, Stream content, string contentType, CancellationToken ct)
    {
        using var memory = new MemoryStream(); await content.CopyToAsync(memory, ct); var bytes = memory.ToArray();
        Rules.Require(bytes.Length > 0 && bytes.Length <= 10 * 1024 * 1024 && contentType == "application/pdf" && bytes.AsSpan(0, 5).SequenceEqual("%PDF-"u8), 400, "DOCUMENT_CONTENT_TYPE_NOT_ALLOWED");
        var key = $"{kind}-{id:N}-{Guid.NewGuid():N}.bin"; files[key] = bytes;
        return new(key, contentType, Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
    }
    public Task<DocumentDownload> ReadAsync(string kind, Guid id, string key, string checksum, string fileName, CancellationToken ct)
    {
        Rules.Require(key.StartsWith($"{kind}-{id:N}-", StringComparison.Ordinal), 400, "INVALID_DOCUMENT_OBJECT_KEY");
        Rules.Require(files.TryGetValue(key, out var bytes), 409, "DOCUMENT_BINARY_MISSING");
        Rules.Require(Convert.ToHexString(SHA256.HashData(bytes!)).Equals(checksum, StringComparison.OrdinalIgnoreCase), 409, "DOCUMENT_CHECKSUM_MISMATCH");
        return Task.FromResult(new DocumentDownload(bytes!, "application/pdf", fileName));
    }
    public Task DeleteAsync(string kind, Guid id, string key, CancellationToken ct) { files.TryRemove(key, out _); return Task.CompletedTask; }
    internal static async Task<BusinessRegistrationDocument> LegalAsync(Guid id)
    {
        using var content = new MemoryStream("%PDF-1.7\ncontrolled legal evidence"u8.ToArray());
        var stored = await Shared.PutAsync("registration", id, content, "application/pdf", default);
        return new() { DocumentId = Guid.NewGuid(), RegistrationId = id, DocumentType = "BUSINESS_REGISTRATION_CERTIFICATE",
            FileName = "legal.pdf", ObjectKey = stored.ObjectKey, ContentType = stored.ContentType, ChecksumSha256 = stored.ChecksumSha256, UploadedAt = DateTimeOffset.UtcNow };
    }
}
internal sealed class TestOwnerLookup(ControlledIam? iam = null) : ICompanyOwnerLookup
{
    public Task<IReadOnlyList<CompanyOwnerRecipient>> LookupAsync(Guid tenant, IReadOnlyList<Guid> ids, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<CompanyOwnerRecipient>>(iam is null ? [] : iam.Identities.Values.Where(x => x.Verified && x.Role == "BUSINESS_OWNER" &&
            x.Type == "SYSTEM" && x.CompanyId != null && ids.Contains(x.CompanyId.Value)).DistinctBy(x => x.AccountId)
            .Select(x => new CompanyOwnerRecipient(x.CompanyId!.Value, x.AccountId, $"owner-{x.AccountId:N}@example.test", "Controlled Owner")).ToArray());
}
internal sealed class TestInvitationDelivery : IMembershipInvitationDelivery
{ public Task DeliverAsync(Guid id, CancellationToken ct) => Task.CompletedTask; }
