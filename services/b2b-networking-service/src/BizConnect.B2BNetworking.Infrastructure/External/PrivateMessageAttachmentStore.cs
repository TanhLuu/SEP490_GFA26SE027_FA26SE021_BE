using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using System.Security.Cryptography;
using BizConnect.B2BNetworking.Application.Features.Messaging;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.B2BNetworking.Infrastructure.External;

/// Private persistent storage. Files are accessible only through the authorized content endpoint.
public sealed class PrivateMessageAttachmentStore(
    IConfiguration configuration, IHostEnvironment environment, MessagingLimits limits,
    ILogger<PrivateMessageAttachmentStore> logger) : IPrivateMessageAttachmentStore
{
    private readonly string root = Path.GetFullPath(configuration["Messaging:AttachmentStoragePath"]
        ?? Path.Combine(environment.ContentRootPath, "App_Data", "PrivateMessageFiles"));

    public async Task<VerifiedAttachment> SaveAsync(MessageFileUpload upload, CancellationToken ct)
    {
        var name = Path.GetFileName(upload.FileName.Replace('\\', '/')).Trim();
        if (name.Length is < 1 or > 255 || name.Any(char.IsControl))
            throw new RequestFailure(400, "MESSAGE_ATTACHMENT_CONTENT_INVALID");
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await upload.Content.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > limits.MaxAttachmentBytes)
                throw new RequestFailure(413, "MESSAGE_ATTACHMENT_TOO_LARGE");
            await buffer.WriteAsync(chunk.AsMemory(0, read), ct);
        }
        if (buffer.Length == 0) throw new RequestFailure(400, "MESSAGE_ATTACHMENT_CONTENT_INVALID");
        var bytes = buffer.ToArray();
        var type = MessageAttachmentPolicy.ContentType(name, bytes);
        var key = Guid.NewGuid().ToString("N");
        var metadata = new VerifiedAttachment(name, key, type, bytes.LongLength, Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
        try
        {
            Directory.CreateDirectory(root);
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(root, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            await using var output = new FileStream(Location(key), FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(Location(key), UnixFileMode.UserRead | UnixFileMode.UserWrite);
            await output.WriteAsync(bytes, ct);
            return metadata;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            await DeleteAsync(metadata);
            if (error is OperationCanceledException) throw;
            throw new RequestFailure(503, "MESSAGE_ATTACHMENT_STORAGE_UNAVAILABLE");
        }
    }

    public async Task<Stream> OpenAsync(VerifiedAttachment file, CancellationToken ct)
    {
        FileStream? stream = null;
        try
        {
            stream = new FileStream(Location(file.ObjectKey), FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
            if (stream.Length != file.FileSizeBytes || stream.Length > limits.MaxAttachmentBytes)
                throw new RequestFailure(503, "MESSAGE_ATTACHMENT_STORAGE_UNAVAILABLE");
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, ct));
            if (!hash.Equals(file.ChecksumSha256, StringComparison.OrdinalIgnoreCase))
                throw new RequestFailure(503, "MESSAGE_ATTACHMENT_STORAGE_UNAVAILABLE");
            stream.Position = 0;
            return stream;
        }
        catch (Exception error)
        {
            if (stream is not null) await stream.DisposeAsync();
            if (error is FileNotFoundException or DirectoryNotFoundException)
                throw new RequestFailure(404, "ATTACHMENT_NOT_FOUND");
            if (error is IOException or UnauthorizedAccessException)
                throw new RequestFailure(503, "MESSAGE_ATTACHMENT_STORAGE_UNAVAILABLE");
            throw;
        }
    }

    public Task DeleteAsync(VerifiedAttachment file)
    {
        try { File.Delete(Location(file.ObjectKey)); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        { logger.LogWarning("Could not remove an uncommitted private message attachment {ObjectKey}", file.ObjectKey); }
        return Task.CompletedTask;
    }

    private string Location(string key)
    {
        if (!Guid.TryParseExact(key, "N", out _)) throw new RequestFailure(404, "ATTACHMENT_NOT_FOUND");
        return Path.Combine(root, key + ".bin");
    }
}
