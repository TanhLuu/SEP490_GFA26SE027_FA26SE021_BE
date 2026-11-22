using System.Security.Cryptography;
using BizConnect.Storage;

namespace BizConnect.PlatformTenant.UnitTests.Common;

public sealed class FakePrivateFiles : IPrivateFileStorage
{
    public Dictionary<string, (string Kind, Guid Owner, byte[] Bytes)> Stored { get; } = [];
    public List<(string Kind, Guid Owner, string Key)> Reads { get; } = [];
    public List<string> Deleted { get; } = [];
    public int Puts { get; private set; }
    public Exception? Failure { get; set; }
    public Exception? DeleteFailure { get; set; }
    public Task<StoredPrivateFile> PutAsync(string kind, Guid owner, Guid file, byte[] bytes, CancellationToken ct)
    {
        Puts++;
        if (Failure is not null) throw Failure;
        var key = $"{kind}/{owner:N}/{file:N}";
        if (!Stored.TryAdd(key, (kind, owner, bytes.ToArray()))) throw new IOException("Immutable object already exists");
        return Task.FromResult(new StoredPrivateFile(key, Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(), bytes.Length));
    }
    public Task<byte[]> ReadAsync(string kind, Guid owner, string key, string checksum, int size, CancellationToken ct)
    {
        Reads.Add((kind, owner, key));
        if (Failure is not null) throw Failure;
        if (!Stored.TryGetValue(key, out var row) || row.Kind != kind || row.Owner != owner || row.Bytes.Length != size || Convert.ToHexString(SHA256.HashData(row.Bytes)).ToLowerInvariant() != checksum)
            throw new PrivateFileException("PRIVATE_FILE_NOT_FOUND", 404);
        return Task.FromResult(row.Bytes.ToArray());
    }
    public Task DeleteAsync(string kind, Guid owner, string key, CancellationToken ct)
    {
        Deleted.Add(key);
        if (DeleteFailure is not null) throw DeleteFailure;
        if (Stored.TryGetValue(key, out var row) && row.Kind == kind && row.Owner == owner) Stored.Remove(key);
        return Task.CompletedTask;
    }
}
