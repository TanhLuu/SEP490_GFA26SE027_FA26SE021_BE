using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.EmailConfigurations;
using BizConnect.Notification.Application.Features.EmailDeliveries;
using BizConnect.Notification.Application.Features.EmailTemplates;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;

namespace BizConnect.Notification.UnitTests.Common;

/// <summary>The single SMTP configuration row. Saving a changed existing row advances its version, like the database.</summary>
public sealed class FakeEmailConfigurationStore : IEmailConfigurationStore
{
    private bool _added;
    public EmailConfiguration? Current { get; set; }
    public int Locks { get; private set; }
    public int Saves { get; private set; }

    public async Task<T> InLockAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct) { Locks++; return await work(ct); }
    public Task<EmailConfiguration?> CurrentAsync(CancellationToken ct) => Task.FromResult(Current);
    public void Add(EmailConfiguration configuration) { Current = configuration; _added = true; }

    public Task SaveAsync(CancellationToken ct)
    {
        Saves++;
        if (!_added && Current is not null) Current.Version++;
        _added = false;
        return Task.CompletedTask;
    }
}

/// <summary>Stands in for AES-GCM: a well-formed envelope that records what was protected.</summary>
public sealed class FakeCredentialCipher : ICredentialCipher
{
    public List<string> Protected { get; } = [];

    public ProtectedCredential Protect(string plaintext, Guid configurationId)
    {
        Protected.Add(plaintext);
        return new(new byte[29 + plaintext.Length], "k1");
    }

    public string Unprotect(byte[] ciphertext, string keyVersion, Guid configurationId) => throw new NotSupportedException();
}

/// <summary>A fixed key source for the real credential cipher.</summary>
public sealed class FakeCredentialKeys : ICredentialKeySource
{
    private readonly Dictionary<string, byte[]> _keys = new() { ["k1"] = Enumerable.Range(1, 32).Select(i => (byte)i).ToArray(),
        ["k2"] = Enumerable.Range(101, 32).Select(i => (byte)i).ToArray() };
    public string CurrentVersion { get; set; } = "k1";
    public byte[] GetKey(string version) => _keys[version].ToArray();
}

/// <summary>SMTP transport double: returns a chosen category or throws.</summary>
public sealed class FakeEmailTransport : IEmailTransport
{
    public TransportCategory Result { get; set; } = TransportCategory.Success;
    public Exception? Failure { get; set; }
    public List<TransientEmail> Sent { get; } = [];
    public int Verifications { get; private set; }

    public Task<EmailTransportResult> VerifyAsync(EmailConnection configuration, CancellationToken ct)
    {
        Verifications++;
        if (Failure is not null) throw Failure;
        return Task.FromResult(new EmailTransportResult(Result));
    }

    public Task<EmailTransportResult> SendAsync(EmailConnection configuration, TransientEmail message, CancellationToken ct)
    {
        if (Failure is not null) throw Failure;
        Sent.Add(message);
        return Task.FromResult(new EmailTransportResult(Result));
    }
}

/// <summary>Delivery bookkeeping: request ids already handled, the active sender and templates, claims and completions.</summary>
public sealed class FakeEmailDeliveryStore : IEmailDeliveryStore
{
    public Dictionary<Guid, EmailDeliveryResult> Done { get; } = new();
    public EmailConfiguration? Active { get; set; } = TestData.Configuration();
    public ActiveEmailTemplate? Template { get; set; } = TestData.ActiveReset();
    public EmailDeliveryResult? ClaimedByOther { get; set; }
    public Exception? StorageFailure { get; set; }
    public List<DeliveryClaim> Claims { get; } = [];
    public List<(Guid AttemptId, EmailTransportResult Result)> Completions { get; } = [];

    public Task<EmailDeliveryResult?> FindAsync(DeliveryIdentity identity, CancellationToken ct)
    {
        if (StorageFailure is not null) throw StorageFailure;
        return Task.FromResult(Done.GetValueOrDefault(identity.RequestId));
    }

    public Task<EmailConfiguration?> GetActiveConfigurationAsync(CancellationToken ct) => Task.FromResult(Active);

    public Task<ActiveEmailTemplate> GetActiveTemplateAsync(string logicalCode, CancellationToken ct) =>
        Template is null ? throw new AdminFault(409, "EMAIL_TEMPLATE_VERSION_NOT_ACTIVE") : Task.FromResult(Template);

    public Task<(Guid? ClaimedAttemptId, EmailDeliveryResult? Existing)> ClaimAsync(DeliveryClaim claim, CancellationToken ct)
    {
        Claims.Add(claim);
        return Task.FromResult<(Guid?, EmailDeliveryResult?)>(ClaimedByOther is not null ? (null, ClaimedByOther) : (Guid.NewGuid(), null));
    }

    public Task CompleteAsync(Guid attemptId, EmailTransportResult transportResult, CancellationToken ct)
    {
        Completions.Add((attemptId, transportResult));
        return Task.CompletedTask;
    }
}

/// <summary>E-mail templates and versions kept in lists; saves are counted.</summary>
public sealed class FakeEmailTemplateStore : IEmailTemplateStore
{
    public List<NotificationTemplate> Templates { get; } = [];
    public List<NotificationTemplateVersion> Versions { get; } = [];
    public int Saves { get; private set; }

    public async Task<T> InLockAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct) => await work(ct);
    public Task<IReadOnlyList<NotificationTemplate>> ListAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<NotificationTemplate>>(Templates.ToArray());
    public Task<NotificationTemplate?> FindAsync(Guid templateId, CancellationToken ct) =>
        Task.FromResult(Templates.FirstOrDefault(t => t.NotificationTemplateId == templateId));
    public Task<IReadOnlyList<NotificationTemplateVersion>> VersionsAsync(Guid templateId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<NotificationTemplateVersion>>(Versions.Where(v => v.NotificationTemplateId == templateId && v.Channel == NotificationChannel.EMAIL)
            .OrderByDescending(v => v.VersionNo).ToArray());
    public Task<NotificationTemplateVersion?> FindVersionAsync(Guid templateId, Guid versionId, CancellationToken ct) =>
        Task.FromResult(Versions.FirstOrDefault(v => v.NotificationTemplateId == templateId && v.TemplateVersionId == versionId));
    public Task<NotificationTemplateVersion?> ActiveVersionAsync(Guid templateId, CancellationToken ct) =>
        Task.FromResult(Versions.FirstOrDefault(v => v.NotificationTemplateId == templateId && v.IsActive));
    public void AddVersion(NotificationTemplateVersion version) => Versions.Add(version);
    public Task SaveAsync(CancellationToken ct) { Saves++; return Task.CompletedTask; }
}
