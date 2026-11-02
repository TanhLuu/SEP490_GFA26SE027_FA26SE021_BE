using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Common;
using System.Text.RegularExpressions;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.MerchantConfiguration;
public sealed class MerchantConfigurationInput
{
    public Guid? ExpectedVersion { get; init; }
    public string MerchantId { get; init; } = string.Empty;
    public string? ApiKey { get; init; }
    public string? ChecksumKey { get; init; }

    public override string ToString() => "[REDACTED]";
}

public sealed record MerchantConfigurationView(Guid PaymentChannelId, string? MerchantId, bool CredentialConfigured, Guid? Version, Guid? TenantPaymentConfigurationId, DateTimeOffset? UpdatedAt, string? WebhookStatus = null, MerchantReceivingConfiguration? TenantConfiguration = null, MerchantReceivingConfiguration? ReceivingConfiguration = null, bool SharedWithOtherUnits = false);
public sealed record MerchantReceivingConfiguration(Guid TenantPaymentConfigurationId, string MerchantId, ActiveStatus Status, bool IsDefault);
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
    Task<bool> SharedAsync(PaymentProvider provider, string merchant, string scopeType, Guid scopeId, CancellationToken ct);
    Task<MerchantCredential?> FindAsync(Guid id, CancellationToken ct);
    void Add(MerchantCredential credential);
    void Add(TenantPaymentConfiguration configuration);
    Task SaveAsync(CancellationToken ct);
}

public interface IMerchantReceivingStore
{
    Task<TenantPaymentConfiguration?> ConfigurationAsync(Guid id, Guid tenant, CancellationToken ct);
    Task<TenantPaymentConfiguration?> DefaultForTenantAsync(Guid tenant, CancellationToken ct);
}

public interface IMerchantCredentialSource
{
    Task<MerchantCredential?> CurrentPlatformAsync(PaymentProvider provider, CancellationToken ct);
    Task<MerchantCredential?> FindAsync(Guid id, CancellationToken ct);
    Task<PayOsCredentials?> PayOsAsync(string reference, CancellationToken ct);
    Task AuthorizeLegacyTenantAsync(string reference, PaymentProvider provider, Guid tenantId, CancellationToken ct) => Task.FromException(new BillingException(422, "TENANT_MERCHANT_SCOPE_NOT_CONFIGURED"));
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
    public static Guid? Parse(string reference) => reference.StartsWith(Prefix, StringComparison.Ordinal) && Guid.TryParseExact(reference[Prefix.Length..], "N", out var id) ? id : null;
    public static void Bind(MerchantCredential c, PaymentProvider provider, string merchant, Guid? configurationId)
    {
        BillingActor.Require(c.ProviderCode == provider && c.MerchantId == merchant && c.TenantPaymentConfigurationId == configurationId && (configurationId is null ? c.ScopeType == "PLATFORM" && c.ScopeId == Guid.Empty : c.ScopeType == "TENANT"), 422, "PAYMENT_DESTINATION_UNAVAILABLE");
    }
}
