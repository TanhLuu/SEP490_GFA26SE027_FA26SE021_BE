using System.Security.Cryptography;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

public sealed class TenantOperationsDomainTests
{
    private static readonly DateTimeOffset Now =
        new(2027, 10, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void UsageSnapshot_ValidatesValueAndPeriod()
    {
        var valid = TenantUsageSnapshot.Create(
            Guid.NewGuid(), Guid.NewGuid(), 12.5m, Now, Now.AddDays(1), Now.AddDays(1));
        Assert.Equal(12.5m, valid.UsageValue);
        Assert.Throws<DomainValidationException>(() => TenantUsageSnapshot.Create(
            Guid.NewGuid(), Guid.NewGuid(), -1m, Now, Now.AddDays(1), Now));
        Assert.Throws<DomainValidationException>(() => TenantUsageSnapshot.Create(
            Guid.NewGuid(), Guid.NewGuid(), 1m, Now, Now, Now));
    }

    [Fact]
    public void SupportRequest_DoesNotCreateGrantAndUsesExplicitTransitions()
    {
        var request = SupportRequest.Create(
            Guid.NewGuid(), Guid.NewGuid(), "TECHNICAL", "Help", "Details", Now);

        Assert.Equal(SupportRequestStatus.OPEN, request.Status);
        Assert.Empty(request.AccessGrants);
        Assert.True(request.Start());
        Assert.True(request.Resolve(Now.AddHours(1)));
        Assert.True(request.Close());
        Assert.Equal(SupportRequestStatus.CLOSED, request.Status);
    }

    [Fact]
    public void SupportGrant_RequiresFutureExpiryAndRevocationInvalidatesIt()
    {
        Assert.Throws<DomainValidationException>(() => SupportAccessGrant.Create(
            Guid.NewGuid(), Guid.NewGuid(), "TENANT_PROFILE_READ", "Support", Now, Now));
        var accountId = Guid.NewGuid();
        var grant = SupportAccessGrant.Create(
            Guid.NewGuid(), accountId, "TENANT_PROFILE_READ", "Support", Now, Now.AddHours(1));
        Assert.True(grant.IsValidAt(accountId, "TENANT_PROFILE_READ", Now.AddMinutes(1)));
        Assert.False(grant.IsValidAt(accountId, "TENANT_SETTINGS_READ", Now.AddMinutes(1)));
        Assert.False(grant.IsValidAt(accountId, "TENANT_PROFILE_READ", Now.AddHours(2)));
        grant.Revoke(Now.AddMinutes(2));
        Assert.False(grant.IsValidAt(accountId, "TENANT_PROFILE_READ", Now.AddMinutes(3)));
    }

    [Fact]
    public void ExportPackage_ReadyRequiresMetadataAndPreservesStateMachine()
    {
        var package = TenantExportPackage.Request(Guid.NewGuid(), Guid.NewGuid(), Now);
        Assert.Equal(TenantExportPackageStatus.REQUESTED, package.Status);
        package.StartGenerating();
        Assert.Throws<DomainValidationException>(() => package.MarkReady(
            "exports/file.zip", "bad", 1, Now, Now.AddDays(1)));
        package.MarkReady(
            "exports/file.zip", new string('a', 64), 10, Now, Now.AddDays(1));
        Assert.Equal(TenantExportPackageStatus.READY, package.Status);
        Assert.True(package.MarkDownloaded());
        Assert.False(package.MarkDownloaded());
        Assert.True(package.Expire(Now.AddDays(1)));
        Assert.False(package.Expire(Now.AddDays(1)));
    }

    [Fact]
    public async Task ExportStorageContract_CanBeTestedWithoutAProductionProvider()
    {
        ITenantExportStorage storage = new FakeTenantExportStorage();
        var content = "platform-tenant-owned-data"u8.ToArray();

        var stored = await storage.StoreAsync(
            new TenantExportStorageWrite(
                Guid.NewGuid(),
                Guid.NewGuid(),
                new MemoryStream(content),
                "application/zip"),
            CancellationToken.None);

        Assert.Equal(Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant(), stored.ChecksumSha256);
        Assert.Equal(content.LongLength, stored.Length);

        await using var opened = await storage.OpenReadAsync(
            stored.ObjectKey,
            CancellationToken.None);
        using var copy = new MemoryStream();
        await opened.CopyToAsync(copy, CancellationToken.None);
        Assert.Equal(content, copy.ToArray());

        await storage.DeleteAsync(stored.ObjectKey, CancellationToken.None);
        await Assert.ThrowsAsync<FileNotFoundException>(() => storage.OpenReadAsync(
            stored.ObjectKey,
            CancellationToken.None));
    }

    private sealed class FakeTenantExportStorage : ITenantExportStorage
    {
        private readonly Dictionary<string, byte[]> objects = [];

        public async Task<TenantExportStoredObject> StoreAsync(
            TenantExportStorageWrite write,
            CancellationToken cancellationToken)
        {
            using var buffer = new MemoryStream();
            await write.Content.CopyToAsync(buffer, cancellationToken);
            var content = buffer.ToArray();
            var objectKey = $"test/{write.TenantId}/{write.ExportPackageId}.zip";
            objects.Add(objectKey, content);

            return new TenantExportStoredObject(
                objectKey,
                Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant(),
                content.LongLength);
        }

        public Task<Stream> OpenReadAsync(string objectKey, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!objects.TryGetValue(objectKey, out var content))
            {
                throw new FileNotFoundException("The export object does not exist.", objectKey);
            }

            return Task.FromResult<Stream>(new MemoryStream(content, writable: false));
        }

        public Task DeleteAsync(string objectKey, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            objects.Remove(objectKey);
            return Task.CompletedTask;
        }
    }
}
