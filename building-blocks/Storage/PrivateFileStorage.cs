using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace BizConnect.Storage;

/// <summary>Filesystem adapter for private, immutable, checksummed objects; never served by static-file middleware.</summary>
public sealed class PrivateFileStorage(IConfiguration config, IHostEnvironment environment) : IPrivateFileStorage
{
    public const int MaximumBytes = 10 * 1024 * 1024;
    private string Root()
    {
        var configured = config["PrivateFileStorage:RootPath"];
        if (string.IsNullOrWhiteSpace(configured) && !environment.IsDevelopment() && environment.EnvironmentName != "Testing")
            throw new PrivateFileException("PRIVATE_FILE_STORAGE_NOT_CONFIGURED");
        var root = Path.GetFullPath(configured ?? Path.Combine(environment.ContentRootPath, ".local", "private-files"));
        Directory.CreateDirectory(root);
        for (var part = new DirectoryInfo(root); part is not null; part = part.Parent)
            if ((part.Attributes & FileAttributes.ReparsePoint) != 0) throw new PrivateFileException("PRIVATE_FILE_STORAGE_UNSAFE_PATH");
        return root;
    }

    private string Resolve(string kind, Guid owner, string key)
    {
        if (kind is not ("tenant-change" or "tenant-legal" or "support" or "article" or "tenant-logo" or "tenant-favicon") || owner == Guid.Empty)
            throw new PrivateFileException("PRIVATE_FILE_SCOPE_INVALID", 400);
        var prefix = $"{kind}-{owner:N}-";
        if (!key.StartsWith(prefix, StringComparison.Ordinal) || key.Length != prefix.Length + 36 ||
            !key.EndsWith(".bin", StringComparison.Ordinal) || !Guid.TryParseExact(key.AsSpan(prefix.Length, 32), "N", out _))
            throw new PrivateFileException("PRIVATE_FILE_KEY_INVALID", 400);
        var path = Path.Combine(Root(), key);
        if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new PrivateFileException("PRIVATE_FILE_STORAGE_UNSAFE_PATH");
        return path;
    }

    public async Task<StoredPrivateFile> PutAsync(string kind, Guid owner, Guid file, byte[] bytes, CancellationToken ct)
    {
        if (file == Guid.Empty || bytes.Length is < 1 or > MaximumBytes) throw new PrivateFileException("PRIVATE_FILE_SIZE_INVALID", 400);
        var key = $"{kind}-{owner:N}-{file:N}.bin"; var path = Resolve(kind, owner, key);
        var checksum = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        // Write privately then publish atomically. Cancellation never leaves a partial object at its final key.
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".part";
        try
        {
            await using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await output.WriteAsync(bytes, ct); await output.FlushAsync(ct); output.Flush(flushToDisk: true);
            }
            File.Move(temporary, path, overwrite: false);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
        // Verify the exact durable bytes before returning a reference that can enter the DB.
        await ReadAsync(kind, owner, key, checksum, bytes.Length, ct);
        return new(key, checksum, bytes.Length);
    }

    public async Task<byte[]> ReadAsync(string kind, Guid owner, string key, string checksum, int size, CancellationToken ct)
    {
        var path = Resolve(kind, owner, key);
        if (size is < 1 or > MaximumBytes || !File.Exists(path) || new FileInfo(path).Length != size)
            throw new PrivateFileException("PRIVATE_FILE_MISSING_OR_SIZE_MISMATCH", 409);
        var bytes = await File.ReadAllBytesAsync(path, ct);
        if (!string.Equals(Convert.ToHexString(SHA256.HashData(bytes)), checksum, StringComparison.OrdinalIgnoreCase))
            throw new PrivateFileException("PRIVATE_FILE_CHECKSUM_MISMATCH", 409);
        return bytes;
    }

    public Task DeleteAsync(string kind, Guid owner, string key, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested(); File.Delete(Resolve(kind, owner, key)); return Task.CompletedTask;
    }
}

public static class PrivateFileStorageRegistration
{
    public static IServiceCollection AddPrivateFileStorage(this IServiceCollection services) =>
        services.AddSingleton<IPrivateFileStorage, PrivateFileStorage>();
}
