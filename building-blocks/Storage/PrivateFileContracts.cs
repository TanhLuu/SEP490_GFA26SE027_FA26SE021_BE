namespace BizConnect.Storage;

public sealed record StoredPrivateFile(string ObjectKey, string ChecksumSha256, int Size);
public sealed class PrivateFileException(string code, int status = 503) : IOException(code)
{
    public string Code { get; } = code;
    public int Status { get; } = status;
}

/// <summary>Private immutable objects. Callers authorize the owning resource before reading.</summary>
public interface IPrivateFileStorage
{
    Task<StoredPrivateFile> PutAsync(string kind, Guid owner, Guid file, byte[] bytes, CancellationToken ct);
    Task<byte[]> ReadAsync(string kind, Guid owner, string key, string checksum, int size, CancellationToken ct);
    Task DeleteAsync(string kind, Guid owner, string key, CancellationToken ct);
}
