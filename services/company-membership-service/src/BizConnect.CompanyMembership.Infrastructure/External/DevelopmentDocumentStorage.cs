using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Documents;
namespace BizConnect.CompanyMembership.Infrastructure.External;
// Private Development-only binary store; Production must replace this port with its storage provider.
public sealed class DevelopmentDocumentStorage(IConfiguration configuration, IHostEnvironment environment) : IDocumentStorage
{
    public const int MaximumBytes = 10 * 1024 * 1024;
    private string Root()
    {
        Rules.Require(environment.IsDevelopment(), 503, "DOCUMENT_STORAGE_NOT_CONFIGURED");
        var root = Path.GetFullPath(configuration["DocumentStorage:RootPath"] ?? Path.Combine(environment.ContentRootPath, ".local", "documents"));
        Directory.CreateDirectory(root);
        for (var part = new DirectoryInfo(root); part is not null; part = part.Parent)
            Rules.Require((part.Attributes & FileAttributes.ReparsePoint) == 0, 503, "DOCUMENT_STORAGE_UNSAFE_PATH");
        return root;
    }

    private string Resolve(string kind, Guid id, string key)
    {
        Rules.Require(kind is "registration" or "verification" or "logo" && id != Guid.Empty, 400, "INVALID_DOCUMENT_SCOPE");
        var prefix = $"{kind}-{id:N}-";
        Rules.Require(key.StartsWith(prefix, StringComparison.Ordinal) && key.Length == prefix.Length + 36 && Guid.TryParseExact(key.Substring(prefix.Length, 32), "N", out _) && key.EndsWith(".bin", StringComparison.Ordinal), 400, "INVALID_DOCUMENT_OBJECT_KEY");
        var path = Path.Combine(Root(), key);
        if (File.Exists(path))
            Rules.Require((File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0, 503, "DOCUMENT_STORAGE_UNSAFE_PATH");
        return path;
    }

    private static string Detect(byte[] b)
    {
        if (b.Length >= 5 && b.AsSpan(0, 5).SequenceEqual("%PDF-"u8))
            return "application/pdf";
        if (b.Length >= 8 && b.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
            return "image/png";
        if (b.Length >= 3 && b[0] == 255 && b[1] == 216 && b[2] == 255)
            return "image/jpeg";
        throw new BusinessException(400, "DOCUMENT_CONTENT_TYPE_NOT_ALLOWED");
    }

    public async Task<StoredDocument> PutAsync(string kind, Guid id, Stream content, string contentType, CancellationToken ct)
    {
        Rules.Require(contentType is "application/pdf" or "image/png" or "image/jpeg", 400, "DOCUMENT_CONTENT_TYPE_NOT_ALLOWED");
        var key = $"{kind}-{id:N}-{Guid.NewGuid():N}.bin";
        var path = Resolve(kind, id, key);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int count;
        while ((count = await content.ReadAsync(chunk, ct)) > 0)
        {
            Rules.Require(buffer.Length + count <= MaximumBytes, 413, "DOCUMENT_TOO_LARGE");
            await buffer.WriteAsync(chunk.AsMemory(0, count), ct);
        }

        var bytes = buffer.ToArray();
        Rules.Require(bytes.Length > 0 && Detect(bytes) == contentType, 400, "DOCUMENT_CONTENT_TYPE_MISMATCH");
        RegistrationFileValidation.Validate(bytes, contentType);
        await using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            await output.WriteAsync(bytes, ct);
        return new(key, contentType, Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
    }

    public async Task<DocumentDownload> ReadAsync(string kind, Guid id, string key, string checksum, string fileName, CancellationToken ct)
    {
        var path = Resolve(kind, id, key);
        Rules.Require(File.Exists(path), 409, "DOCUMENT_BINARY_MISSING");
        Rules.Require(new FileInfo(path).Length is> 0 and <= MaximumBytes, 409, "INVALID_DOCUMENT_EVIDENCE");
        var bytes = await File.ReadAllBytesAsync(path, ct);
        Rules.Require(string.Equals(Convert.ToHexString(SHA256.HashData(bytes)), checksum, StringComparison.OrdinalIgnoreCase), 409, "DOCUMENT_CHECKSUM_MISMATCH");
        var contentType = Detect(bytes);
        RegistrationFileValidation.Validate(bytes, contentType);
        return new(bytes, contentType, Path.GetFileName(fileName.Replace('\\', '/')));
    }

    public Task DeleteAsync(string kind, Guid id, string key, CancellationToken ct)
    {
        File.Delete(Resolve(kind, id, key));
        return Task.CompletedTask;
    }
}
