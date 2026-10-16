using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Application.Push;
using BizConnect.Notification.Infrastructure.Push;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace BizConnect.Notification.IntegrationTests;

public sealed class FcmConfigurationPersistenceTests : IAsyncLifetime
{
    private readonly PostgresFixture fixture = new();
    private readonly FcmCredentialProtection protection = new(new EphemeralDataProtectionProvider());
    public Task InitializeAsync() => fixture.InitializeAsync();
    public Task DisposeAsync() => fixture.DisposeAsync();

    [Fact]
    public async Task Saved_configuration_is_encrypted_versioned_dynamic_and_not_overridden_by_server_options()
    {
        using var rsa = RSA.Create(2048);
        var key = rsa.ExportPkcs8PrivateKeyPem(); var actor = Guid.NewGuid();
        await using var db = fixture.Context();
        var tester = new Tester();
        var service = new FcmConfigurationStore(db, protection, Options.Create(new FcmOptions {Enabled = true, ProjectId = "sample-project"}), tester, TimeProvider.System);
        var created = await service.SaveAsync(new(null, "sample-project", "sender@sample-project.iam.gserviceaccount.com", key, true), actor, default);
        Assert.Equal(0, created.Version); Assert.Equal("DATABASE", created.Source);
        Assert.DoesNotContain(key, JsonSerializer.Serialize(created));
        Assert.True((await service.GetRuntimeAsync(default)).Enabled);
        var ciphertext = (await db.FcmConfigurations.AsNoTracking().SingleAsync()).CredentialCiphertext;
        Assert.Equal(key, protection.Unprotect(ciphertext).PrivateKey);
        var recovery = new FcmConfigurationStore(db, new FcmCredentialProtection(new EphemeralDataProtectionProvider()),
            Options.Create(new FcmOptions {Enabled = true}), tester, TimeProvider.System);
        var disabled = await recovery.SaveAsync(new(0, created.ProjectId!, created.ClientEmail!, null, false), actor, default);
        Assert.Equal(1, disabled.Version);
        Assert.False((await service.GetRuntimeAsync(default)).Enabled);
        Assert.Null((await service.GetRuntimeAsync(default)).Credential);
        Assert.True((await service.TestAsync(1, default)).ConnectionVerified);
        Assert.Equal(key, tester.Last!.Credential!.PrivateKey);
        Assert.Equal("CONCURRENCY_CONFLICT", (await Assert.ThrowsAsync<AdminFault>(() => service.SaveAsync(new(0, created.ProjectId!, created.ClientEmail!, null, true), actor, default))).Code);
        Assert.Equal("FCM_PRIVATE_KEY_REQUIRED", (await Assert.ThrowsAsync<AdminFault>(() => service.SaveAsync(new(1, "another-project", created.ClientEmail!, null, true), actor, default))).Code);
        Assert.False((await service.GetStateAsync(default)).Enabled);
        Assert.Equal(actor, (await db.FcmConfigurations.AsNoTracking().SingleAsync()).CreatedByAccountId);
    }
    private sealed class Tester : IFcmConnectionTester
    {
        public FcmRuntimeConfiguration? Last { get; private set; }
        public Task<FcmConnectionResult> TestAsync(FcmRuntimeConfiguration configuration, CancellationToken ct)
        { Last = configuration; return Task.FromResult(new FcmConnectionResult(true, "FCM_CONNECTION_VERIFIED")); }
    }
}
