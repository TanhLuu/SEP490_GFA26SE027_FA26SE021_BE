using BizConnect.Notification.Application.Features.MobilePush;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BizConnect.Notification.Infrastructure.External;

/// <summary>Reads Firebase settings from Push:Fcm. The service account comes from Push:Fcm:CredentialsPath, or from
/// GOOGLE_APPLICATION_CREDENTIALS when no path is set; the key never enters the database.</summary>
public sealed class ServerFcmConfiguration(IOptions<FcmOptions> options, ILogger<ServerFcmConfiguration> log) : IFcmRuntimeConfigurationSource
{
    private readonly Lazy<FcmCredentialMaterial?> credential = new(() => Load(options.Value, log));

    private bool Enabled => options.Value.Enabled && !string.IsNullOrWhiteSpace(options.Value.ProjectId);

    public Task<FcmState> GetStateAsync(CancellationToken ct) => Task.FromResult(new FcmState(Enabled, options.Value.ProjectId));

    public Task<FcmRuntimeConfiguration> GetRuntimeAsync(CancellationToken ct) =>
        Task.FromResult(new FcmRuntimeConfiguration(Enabled, options.Value.ProjectId ?? "", "server", Enabled ? credential.Value : null));

    private static FcmCredentialMaterial? Load(FcmOptions settings, ILogger log)
    {
        var path = settings.CredentialsPath;
        if (string.IsNullOrWhiteSpace(path)) return null; // Application Default Credentials (GOOGLE_APPLICATION_CREDENTIALS)
        try
        {
            if (new FileInfo(path).Length > 65536) throw new InvalidOperationException("FCM_SERVICE_ACCOUNT_INVALID");
            var material = FcmCredentialRules.ReadServiceAccount(File.ReadAllText(path));
            if (material.ProjectId != settings.ProjectId)
                log.LogWarning("Firebase service account project {Actual} differs from Push:Fcm:ProjectId {Expected}.", material.ProjectId, settings.ProjectId);
            return material;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            // The key content is never logged; delivery retries and reports FCM_NOT_CONFIGURED_OR_UNAVAILABLE.
            log.LogError("Firebase service account at Push:Fcm:CredentialsPath could not be read ({Reason}).",
                e is InvalidOperationException ? e.Message : e.GetType().Name);
            return null;
        }
    }
}
