namespace BizConnect.PlatformTenant.Application.Abstractions;

public interface ITenantExportStorage
{
    Task<TenantExportStoredObject> StoreAsync(
        TenantExportStorageWrite write,
        CancellationToken cancellationToken);

    Task<Stream> OpenReadAsync(string objectKey, CancellationToken cancellationToken);

    Task DeleteAsync(string objectKey, CancellationToken cancellationToken);
}

public sealed record TenantExportStorageWrite(
    Guid TenantId,
    Guid ExportPackageId,
    Stream Content,
    string ContentType);

public sealed record TenantExportStoredObject(
    string ObjectKey,
    string ChecksumSha256,
    long Length);
