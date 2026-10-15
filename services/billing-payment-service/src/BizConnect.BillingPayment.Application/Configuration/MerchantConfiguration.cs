using System.Text.RegularExpressions;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using MediatR;

namespace BizConnect.BillingPayment.Application.Configuration;

public sealed class MerchantConfigurationInput
{
    public Guid? ExpectedVersion { get; init; }
    public string MerchantId { get; init; } = string.Empty;
    public string? ApiKey { get; init; }
    public string? ChecksumKey { get; init; }
    public override string ToString() => "[REDACTED]";
}
public sealed record MerchantConfigurationView(Guid PaymentChannelId, string? MerchantId, bool CredentialConfigured,
    Guid? Version, Guid? TenantPaymentConfigurationId, DateTimeOffset? UpdatedAt, string? WebhookStatus = null);
public sealed record GetMerchantConfigurationQuery(Guid ChannelId, Guid? TenantId) : IRequest<MerchantConfigurationView>;
public sealed record SaveMerchantConfigurationCommand(Guid ChannelId, Guid? TenantId, MerchantConfigurationInput Input)
    : IRequest<MerchantConfigurationView>;
public sealed record MerchantConnectionTestInput(Guid? ExpectedVersion);
public sealed record TestMerchantConnectionCommand(Guid ChannelId, Guid? TenantId, Guid? ExpectedVersion)
    : IRequest<MerchantConnectionTestView>;
public sealed record MerchantConnectionTestView(bool Connected, bool CredentialsVerified, DateTimeOffset CheckedAt,
    string WebhookStatus = WebhookRegistration.NotConfigured);
public interface IMerchantConnectionProbe
{
    Task<bool> TestAsync(PaymentProvider provider, string merchant, MerchantSecrets keys, CancellationToken ct);
}
/// <summary>Outcome of registering the Billing webhook URL with the provider for one merchant account.</summary>
public static class WebhookRegistration
{
    public const string Registered = "REGISTERED";
    /// <summary>No public webhook URL is configured (`PayOS:WebhookUrl`); nothing was sent.</summary>
    public const string NotConfigured = "NOT_CONFIGURED";
    /// <summary>The provider refused the URL, e.g. it could not reach it or the keys are wrong.</summary>
    public const string Rejected = "REJECTED";
    public const string Unavailable = "UNAVAILABLE";
    /// <summary>`PayOS:WebhookUrl` is set but is not a public HTTPS URL.</summary>
    public const string InvalidUrl = "URL_INVALID";
}
/// <summary>Points the merchant's provider account at the Billing webhook. Never throws for provider failures.</summary>
public interface IWebhookRegistrar
{
    Task<string> RegisterAsync(PaymentProvider provider, string merchant, MerchantSecrets keys, CancellationToken ct);
}
public sealed record ProtectedMerchantCredential(byte[] Ciphertext, string KeyVersion);
public sealed class MerchantSecrets
{
    public string? ApiKey { get; init; }
    public string? ChecksumKey { get; init; }
    public override string ToString() => "[REDACTED]";
}
public interface IMerchantCipher
{
    ProtectedMerchantCredential Protect(MerchantSecrets secrets, MerchantCredential binding);
    MerchantSecrets Unprotect(MerchantCredential binding);
}
public interface IMerchantStore
{
    Task<T> InScopeTransactionAsync<T>(Guid scopeId, Func<Task<T>> action, CancellationToken ct);
    Task<PaymentChannel?> ChannelAsync(Guid id, CancellationToken ct);
    Task<MerchantCredential?> CurrentAsync(string scopeType, Guid scopeId, Guid channelId, CancellationToken ct);
    Task<MerchantCredential?> CurrentPlatformAsync(PaymentProvider provider, CancellationToken ct);
    Task<MerchantCredential?> FindAsync(Guid id, CancellationToken ct);
    Task<TenantPaymentConfiguration?> ConfigurationAsync(Guid id, Guid tenant, CancellationToken ct);
    void Add(MerchantCredential credential);
    void Add(TenantPaymentConfiguration configuration);
    Task SaveAsync(CancellationToken ct);
}
public interface IMerchantCredentialSource
{
    Task<MerchantCredential?> CurrentPlatformAsync(PaymentProvider provider, CancellationToken ct);
    Task<MerchantCredential?> FindAsync(Guid id, CancellationToken ct);
    Task<PayOsCredentials?> PayOsAsync(string reference, CancellationToken ct);
    Task AuthorizeLegacyTenantAsync(string reference, PaymentProvider provider, Guid tenantId, CancellationToken ct) =>
        Task.FromException(new BillingException(422, "TENANT_MERCHANT_SCOPE_NOT_CONFIGURED"));
}
public interface IMerchantReadiness
{
    Task PlatformAsync(PaymentProvider provider, CancellationToken ct);
    Task TenantAsync(TenantPaymentConfiguration configuration, PaymentProvider provider, CancellationToken ct);
}
public static class MerchantReferences
{
    public const string Prefix = "secret://billing/merchant/";
    public static string Of(Guid id) => Prefix + id.ToString("N");
    public static Guid? Parse(string reference) => reference.StartsWith(Prefix, StringComparison.Ordinal)
        && Guid.TryParseExact(reference[Prefix.Length..], "N", out var id) ? id : null;
    public static void Bind(MerchantCredential c, PaymentProvider provider, string merchant, Guid? configurationId)
    {
        BillingActor.Require(c.ProviderCode == provider && c.MerchantId == merchant &&
            c.TenantPaymentConfigurationId == configurationId &&
            (configurationId is null ? c.ScopeType == "PLATFORM" && c.ScopeId == Guid.Empty : c.ScopeType == "TENANT"),
            422, "PAYMENT_DESTINATION_UNAVAILABLE");
    }
}
public sealed class MerchantConfigurationService(IBillingActor actor, IMerchantStore store, IMerchantCipher cipher, TimeProvider clock, IMerchantConnectionProbe? probe = null,
    IWebhookRegistrar? webhooks = null)
    : IRequestHandler<GetMerchantConfigurationQuery, MerchantConfigurationView>,
      IRequestHandler<SaveMerchantConfigurationCommand, MerchantConfigurationView>,
      IRequestHandler<TestMerchantConnectionCommand, MerchantConnectionTestView>
{
    private (string Type, Guid Id) Authorize(Guid? tenant)
    {
        if (tenant is not null) { actor.Association(tenant.Value); return ("TENANT", tenant.Value); }
        var user = actor.Identity;
        BillingActor.Require(user is not null, 401, "UNAUTHENTICATED");
        BillingActor.Require(user!.RoleKind == "SYSTEM" && user.RoleCode == "SUPER_ADMIN" &&
            user.ScopeType == "PLATFORM" && user.ScopeId is null, 403, "MERCHANT_ADMINISTRATION_FORBIDDEN");
        return ("PLATFORM", Guid.Empty);
    }
    private async Task<PaymentChannel> Channel(Guid id, CancellationToken ct)
    {
        BillingActor.Require(id != Guid.Empty, 400, "INVALID_PAYMENT_CHANNEL_ID");
        var c = await store.ChannelAsync(id, ct) ?? throw new BillingException(404, "PAYMENT_CHANNEL_NOT_FOUND");
        BillingActor.Require(ConfigurationRules.SupportedChannel(c), 409, "PAYMENT_CHANNEL_UNSUPPORTED");
        return c;
    }
    private static MerchantConfigurationView View(Guid channel, MerchantCredential? c) =>
        new(channel, c?.MerchantId, c is not null, c?.MerchantCredentialId, c?.TenantPaymentConfigurationId, c?.CreatedAt);
    public async Task<MerchantConfigurationView> Handle(GetMerchantConfigurationQuery request, CancellationToken ct)
    {
        var scope = Authorize(request.TenantId); await Channel(request.ChannelId, ct);
        return View(request.ChannelId, await store.CurrentAsync(scope.Type, scope.Id, request.ChannelId, ct));
    }
    public async Task<MerchantConnectionTestView> Handle(TestMerchantConnectionCommand request, CancellationToken ct)
    {
        var scope = Authorize(request.TenantId);
        var channel = await Channel(request.ChannelId, ct);
        var current = await store.CurrentAsync(scope.Type, scope.Id, request.ChannelId, ct)
            ?? throw new BillingException(422, "MERCHANT_CREDENTIAL_NOT_AVAILABLE");
        BillingActor.Require(current.MerchantCredentialId == request.ExpectedVersion, 409, "MERCHANT_CONFIGURATION_CHANGED");
        BillingActor.Require(current.ScopeType == scope.Type && current.ScopeId == scope.Id && current.PaymentChannelId == channel.PaymentChannelId &&
            current.ProviderCode == channel.ProviderCode, 422, "PAYMENT_DESTINATION_UNAVAILABLE");
        var keys = cipher.Unprotect(current);
        if (probe is null) throw new BillingException(503, "MERCHANT_TEST_UNAVAILABLE");
        var verified = await probe.TestAsync(channel.ProviderCode, current.MerchantId, keys, ct);
        return new(true, verified, clock.GetUtcNow(), await RegisterWebhook(channel.ProviderCode, current.MerchantId, keys, ct));
    }
    private static string RequiredKey(string? input, string? previous, int max)
    {
        var value = string.IsNullOrEmpty(input) ? previous : input;
        BillingActor.Require(!string.IsNullOrWhiteSpace(value) && value.Length <= max && !value.Any(char.IsControl),
            400, "MERCHANT_CREDENTIAL_REQUIRED");
        return value!;
    }
    private Task<string> RegisterWebhook(PaymentProvider provider, string merchant, MerchantSecrets keys, CancellationToken ct) =>
        webhooks?.RegisterAsync(provider, merchant, keys, ct) ?? Task.FromResult(WebhookRegistration.NotConfigured);
    public async Task<MerchantConfigurationView> Handle(SaveMerchantConfigurationCommand request, CancellationToken ct)
    {
        var scope = Authorize(request.TenantId);
        MerchantSecrets? saved = null; var provider = PaymentProvider.PAYOS;
        var view = await store.InScopeTransactionAsync(scope.Id, async () =>
        {
            var channel = await Channel(request.ChannelId, ct);
            var input = request.Input;
            BillingActor.Require(!string.IsNullOrWhiteSpace(input.MerchantId), 400, "INVALID_MERCHANT_ID");
            var merchant = input.MerchantId.Trim();
            BillingActor.Require(Regex.IsMatch(merchant, "^[A-Za-z0-9_-]{1,100}$", RegexOptions.CultureInvariant), 400, "INVALID_MERCHANT_ID");
            var current = await store.CurrentAsync(scope.Type, scope.Id, channel.PaymentChannelId, ct);
            BillingActor.Require(current?.MerchantCredentialId == input.ExpectedVersion, 409, "MERCHANT_CONFIGURATION_CHANGED");
            // Keys cannot be reused for a different merchant account. Empty fields preserve the same account only.
            var needsOldKeys = string.IsNullOrEmpty(input.ApiKey) || string.IsNullOrEmpty(input.ChecksumKey);
            var old = current?.MerchantId == merchant && needsOldKeys ? cipher.Unprotect(current) : new MerchantSecrets();
            MerchantSecrets secrets = new() { ApiKey = RequiredKey(input.ApiKey, old.ApiKey, 256), ChecksumKey = RequiredKey(input.ChecksumKey, old.ChecksumKey, 256) };
            var credential = new MerchantCredential { MerchantCredentialId = Guid.NewGuid(), ScopeType = scope.Type,
                ScopeId = scope.Id, PaymentChannelId = channel.PaymentChannelId, ProviderCode = channel.ProviderCode,
                MerchantId = merchant, IsCurrent = true, CreatedAt = clock.GetUtcNow() };
            if (scope.Type == "TENANT")
            {
                var config = current?.MerchantId == merchant && current.TenantPaymentConfigurationId is { } configId
                    ? await store.ConfigurationAsync(configId, scope.Id, ct) : null;
                if (config is null)
                {
                    config = new() { TenantPaymentConfigurationId = Guid.NewGuid(), TenantId = scope.Id,
                        PaymentChannelId = channel.PaymentChannelId, DestinationType = DestinationType.MERCHANT_ACCOUNT,
                        VerificationMethod = VerificationMethod.WEBHOOK, Status = ActiveStatus.INACTIVE, CreatedAt = credential.CreatedAt };
                    store.Add(config);
                }
                config.DestinationReference = merchant; config.SecretReference = MerchantReferences.Of(credential.MerchantCredentialId);
                config.UpdatedAt = credential.CreatedAt; credential.TenantPaymentConfigurationId = config.TenantPaymentConfigurationId;
            }
            saved = secrets; provider = channel.ProviderCode;
            var encrypted = cipher.Protect(secrets, credential);
            credential.CredentialCiphertext = encrypted.Ciphertext; credential.CredentialKeyVersion = encrypted.KeyVersion;
            if (current is not null) { current.IsCurrent = false; await store.SaveAsync(ct); }
            store.Add(credential); await store.SaveAsync(ct);
            return View(channel.PaymentChannelId, credential);
        }, ct);
        // After commit: the provider call must not hold the scope transaction, and its failure keeps the saved keys.
        return view with { WebhookStatus = await RegisterWebhook(provider, view.MerchantId!, saved!, ct) };
    }
}
