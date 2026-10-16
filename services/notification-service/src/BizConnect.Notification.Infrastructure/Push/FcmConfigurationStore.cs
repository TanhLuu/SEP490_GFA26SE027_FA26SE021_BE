using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Application.Push;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BizConnect.Notification.Infrastructure.Push;

public sealed class FcmCredentialProtection(IDataProtectionProvider keys)
{
    private readonly IDataProtector protector = keys.CreateProtector("BizConnect.Notification.FirebaseServiceAccount.v1");
    public byte[] Protect(FcmCredentialMaterial credential)
    {
        var plaintext = JsonSerializer.SerializeToUtf8Bytes(credential);
        try { return protector.Protect(plaintext); }
        finally { CryptographicOperations.ZeroMemory(plaintext); }
    }
    public FcmCredentialMaterial Unprotect(byte[] ciphertext)
    {
        byte[]? plaintext = null;
        try
        {
            plaintext = protector.Unprotect(ciphertext);
            return JsonSerializer.Deserialize<FcmCredentialMaterial>(plaintext) ?? throw new CryptographicException();
        }
        catch (Exception e) when (e is CryptographicException or JsonException)
        { throw new AdminFault(503, "FCM_CREDENTIAL_UNAVAILABLE"); }
        finally { if (plaintext is not null) CryptographicOperations.ZeroMemory(plaintext); }
    }
}

public sealed class FcmConfigurationStore(NotificationDbContext db, FcmCredentialProtection protection,
    IOptions<FcmOptions> options, IFcmConnectionTester tester, TimeProvider clock)
    : IFcmAdministration, IFcmRuntimeConfigurationSource
{
    public Task<FcmConfigurationView> GetAsync(CancellationToken ct) => GetStateAsync(ct);
    public async Task<FcmConfigurationView> GetStateAsync(CancellationToken ct)
    {
        var row = await Current(ct);
        if (row is not null) return View(row);
        var legacy = LegacyCredential();
        return new(!string.IsNullOrWhiteSpace(options.Value.ProjectId), options.Value.Enabled, "SERVER",
            options.Value.ProjectId, legacy?.ClientEmail, legacy is not null, null, null);
    }
    public async Task<FcmRuntimeConfiguration> GetRuntimeAsync(CancellationToken ct)
    {
        var row = await Current(ct);
        return row is null
            ? new(options.Value.Enabled, options.Value.ProjectId ?? "", "server", null)
            : new(row.IsEnabled, row.ProjectId, $"database:{row.Version}", row.IsEnabled ? protection.Unprotect(row.CredentialCiphertext) : null);
    }
    public async Task<FcmConfigurationView> SaveAsync(SaveFcmConfiguration request, Guid actor, CancellationToken ct)
    {
        if (actor == Guid.Empty || request.Version < 0) throw new AdminFault(400, "INVALID_REQUEST");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(5700, 3301)", ct);
        var row = await db.FcmConfigurations.SingleOrDefaultAsync(ct);
        if (row is null ? request.Version is not null : row.Version != request.Version)
            throw new AdminFault(409, "CONCURRENCY_CONFLICT");
        FcmCredentialMaterial? credential = null;
        if (!string.IsNullOrEmpty(request.PrivateKey))
            credential = FcmCredentialRules.Validate(request.ProjectId, request.ClientEmail, request.PrivateKey);
        else if (row is null)
            credential = LegacyCredential() ?? throw new AdminFault(400, "FCM_PRIVATE_KEY_REQUIRED");
        var projectId = credential?.ProjectId ?? row!.ProjectId;
        var clientEmail = credential?.ClientEmail ?? row!.ClientEmail;
        if (request.ProjectId != projectId || request.ClientEmail != clientEmail)
            throw new AdminFault(400, "FCM_PRIVATE_KEY_REQUIRED");
        var previousProject = row?.ProjectId ?? options.Value.ProjectId;
        var now = clock.GetUtcNow();
        if (row is null)
        {
            row = new() { CreatedAt = now, CreatedByAccountId = actor };
            db.FcmConfigurations.Add(row);
        }
        else { row.UpdatedByAccountId = actor; row.Version++; }
        row.ProjectId = projectId; row.ClientEmail = clientEmail;
        // Keeping a key does not require decrypting it: SA can disable delivery even if the key ring is unavailable.
        if (credential is not null) row.CredentialCiphertext = protection.Protect(credential);
        row.IsEnabled = request.Enabled; row.UpdatedAt = now;
        if (!string.IsNullOrEmpty(previousProject) && previousProject != row.ProjectId)
            await db.DeviceTokens.Where(d => d.Platform == DevicePlatform.ANDROID && d.Status == DeviceTokenStatus.ACTIVE)
                .ExecuteUpdateAsync(u => u.SetProperty(d => d.Status, DeviceTokenStatus.REVOKED), ct);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new AdminFault(409, "CONCURRENCY_CONFLICT"); }
        await tx.CommitAsync(ct);
        return View(row);
    }
    public async Task<FcmConnectionResult> TestAsync(long? version, CancellationToken ct)
    {
        var row = await Current(ct);
        if (row?.Version != version) throw new AdminFault(409, "CONCURRENCY_CONFLICT");
        var runtime = row is null ? await GetRuntimeAsync(ct)
            : new FcmRuntimeConfiguration(true, row.ProjectId, $"database:{row.Version}", protection.Unprotect(row.CredentialCiphertext));
        if (string.IsNullOrEmpty(runtime.ProjectId)) throw new AdminFault(400, "FCM_CONFIGURATION_NOT_FOUND");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try { return await tester.TestAsync(runtime, timeout.Token); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return new(false, "FCM_TEST_TIMEOUT"); }
    }
    private Task<FcmConfiguration?> Current(CancellationToken ct) => db.FcmConfigurations.AsNoTracking().SingleOrDefaultAsync(ct);
    private static FcmConfigurationView View(FcmConfiguration row) => new(true, row.IsEnabled, "DATABASE", row.ProjectId,
        row.ClientEmail, row.CredentialCiphertext.Length > 0, row.Version, row.UpdatedAt);
    private static FcmCredentialMaterial? LegacyCredential()
    {
        try
        {
            var path = Environment.GetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS");
            if (string.IsNullOrEmpty(path) || !File.Exists(path) || new FileInfo(path).Length > 65536) return null;
            return FcmCredentialRules.ReadServiceAccount(File.ReadAllText(path));
        }
        catch { return null; }
    }
}
