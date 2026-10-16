using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using BizConnect.Notification.Application.Administration;

namespace BizConnect.Notification.Application.Push;

public sealed record SaveFcmConfiguration(long? Version, string ProjectId, string ClientEmail,
    string? PrivateKey, [property: System.Text.Json.Serialization.JsonRequired] bool Enabled)
{
    public override string ToString() => "SaveFcmConfiguration([REDACTED])";
}
public sealed record FcmConfigurationView(bool Configured, bool Enabled, string Source, string? ProjectId,
    string? ClientEmail, bool CredentialConfigured, long? Version, DateTimeOffset? UpdatedAt);
public sealed record FcmConnectionResult(bool ConnectionVerified, string Code);

public sealed record FcmCredentialMaterial(string ProjectId, string ClientEmail, string PrivateKey)
{
    public override string ToString() => "FcmCredentialMaterial([REDACTED])";
}
public sealed record FcmRuntimeConfiguration(bool Enabled, string ProjectId, string CacheKey, FcmCredentialMaterial? Credential)
{
    public override string ToString() => "FcmRuntimeConfiguration([REDACTED])";
}
public interface IFcmRuntimeConfigurationSource
{
    Task<FcmConfigurationView> GetStateAsync(CancellationToken ct);
    Task<FcmRuntimeConfiguration> GetRuntimeAsync(CancellationToken ct);
}
public interface IFcmAdministration
{
    Task<FcmConfigurationView> GetAsync(CancellationToken ct);
    Task<FcmConfigurationView> SaveAsync(SaveFcmConfiguration request, Guid actor, CancellationToken ct);
    Task<FcmConnectionResult> TestAsync(long? version, CancellationToken ct);
}
public interface IFcmConnectionTester
{
    Task<FcmConnectionResult> TestAsync(FcmRuntimeConfiguration configuration, CancellationToken ct);
}

public static class FcmCredentialRules
{
    public static FcmCredentialMaterial Validate(string projectId, string clientEmail, string privateKey)
    {
        if (projectId is null || !Regex.IsMatch(projectId, "^[a-z][a-z0-9-]{4,28}[a-z0-9]$") ||
            clientEmail is null || clientEmail.Length > 320 || !Regex.IsMatch(clientEmail, "^[a-zA-Z0-9._-]+@[a-z0-9-]+\\.iam\\.gserviceaccount\\.com$"))
            throw new AdminFault(400, "FCM_SERVICE_ACCOUNT_INVALID");
        if (string.IsNullOrWhiteSpace(privateKey) || privateKey.Length > 16384)
            throw new AdminFault(400, "FCM_PRIVATE_KEY_INVALID");
        try
        {
            using var rsa = RSA.Create();
            rsa.ImportFromPem(privateKey);
            if (rsa.KeySize < 2048 || rsa.ExportParameters(true).D is null) throw new CryptographicException();
        }
        catch (Exception e) when (e is CryptographicException or ArgumentException)
        { throw new AdminFault(400, "FCM_PRIVATE_KEY_INVALID"); }
        return new(projectId, clientEmail, privateKey);
    }

    public static FcmCredentialMaterial ReadServiceAccount(string json)
    {
        if (json.Length > 65536) throw new AdminFault(400, "FCM_SERVICE_ACCOUNT_INVALID");
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.GetProperty("type").GetString() != "service_account") throw new JsonException();
            // Ignore token_uri, universe_domain and other imported endpoints. Only the typed Google credential is used.
            return Validate(root.GetProperty("project_id").GetString()!, root.GetProperty("client_email").GetString()!,
                root.GetProperty("private_key").GetString()!);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        { throw new AdminFault(400, "FCM_SERVICE_ACCOUNT_INVALID"); }
    }
}
