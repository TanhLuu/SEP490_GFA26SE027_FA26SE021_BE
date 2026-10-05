using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Configuration;

public sealed class BillingException(int status, string code) : Exception(code)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}
public sealed record BillingIdentity(Guid AccountId, string RoleCode, string RoleKind, string ScopeType, Guid? ScopeId);
public interface IBillingIdentityVerifier { Task<BillingIdentity?> VerifyAsync(string bearer, CancellationToken ct); }
public interface IBillingActor
{
    BillingIdentity? Identity { get; }
    void Association(Guid tenantId);
    void ChannelReader();
}
public sealed class BillingActor : IBillingActor
{
    public BillingIdentity? Identity { get; private set; }
    public void SetVerifiedIdentity(BillingIdentity identity) => Identity = identity;
    public void Association(Guid tenantId)
    {
        Require(tenantId != Guid.Empty, 400, "INVALID_TENANT_ID");
        Require(Identity is not null, 401, "UNAUTHENTICATED");
        Require(Identity!.RoleKind == "SYSTEM" && Identity.RoleCode == "ASSOCIATION_ADMIN" && Identity.ScopeType == "TENANT"
            && Identity.ScopeId == tenantId, 403, "TENANT_ADMINISTRATION_FORBIDDEN");
        // CUSTOM delegation is denied until its actual IAM financial permission contract is verified.
    }
    public void ChannelReader()
    {
        Require(Identity is not null, 401, "UNAUTHENTICATED");
        Require(Identity!.RoleKind == "SYSTEM" &&
            (Identity.RoleCode == "SUPER_ADMIN" && Identity.ScopeType == "PLATFORM" ||
             Identity.RoleCode == "ASSOCIATION_ADMIN" && Identity.ScopeType == "TENANT" && Identity.ScopeId is not null),
            403, "CHANNEL_ACCESS_FORBIDDEN");
    }
    public static void Require(bool condition, int status, string code) { if (!condition) throw new BillingException(status, code); }
}
public sealed record Page<T>(IReadOnlyList<T> Items, int PageNumber, int PageSize, int Total);
public sealed class ChargeRuleCreate
{
    public Guid TenantId { get; init; }
    public ChargeType ChargeType { get; init; }
    public Guid SourceRefId { get; init; }
    public decimal Amount { get; init; }
    public string Currency { get; init; } = string.Empty;
    public BillingCycle BillingCycle { get; init; }
    public DateTimeOffset EffectiveFrom { get; init; }
    public DateTimeOffset? EffectiveTo { get; init; }
}
public sealed class ChargeRuleUpdate
{
    public decimal Amount { get; init; }
    public string Currency { get; init; } = string.Empty;
    public DateTimeOffset? EffectiveTo { get; init; }
}
public sealed record ChargeRuleView(Guid ChargeRuleId, Guid TenantId, ChargeType ChargeType, Guid SourceRefId,
    decimal Amount, string Currency, BillingCycle BillingCycle, DateTimeOffset EffectiveFrom, DateTimeOffset? EffectiveTo,
    ActiveStatus Status, DateTimeOffset CreatedAt);
public sealed record PaymentChannelView(Guid PaymentChannelId, string Code, PaymentProvider ProviderCode,
    PaymentChannelType ChannelType, string DisplayName, ActiveStatus Status);
public sealed class TenantConfigurationCreate
{
    public Guid TenantId { get; init; }
    public Guid PaymentChannelId { get; init; }
    public DestinationType DestinationType { get; init; }
    public string DestinationReference { get; init; } = string.Empty;
    public string? SecretReference { get; init; }
    public VerificationMethod VerificationMethod { get; init; }
}
public sealed class TenantConfigurationUpdate
{
    public string DestinationReference { get; init; } = string.Empty;
    public string? SecretReference { get; init; }
    public bool ClearSecretReference { get; init; }
    public VerificationMethod VerificationMethod { get; init; }
}
public sealed record TenantConfigurationView(Guid TenantPaymentConfigurationId, Guid TenantId, Guid PaymentChannelId,
    DestinationType DestinationType, string DestinationReference, bool SecretReferenceConfigured,
    VerificationMethod VerificationMethod, bool IsDefault, ActiveStatus Status, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed class ConfigurationCommand { }

public interface IBillingConfigurationStore
{
    Task<T> InTenantTransactionAsync<T>(Guid tenantId, Func<Task<T>> operation, CancellationToken ct);
    Task<ChargeRule?> RuleAsync(Guid id, Guid tenantId, CancellationToken ct);
    Task<IReadOnlyList<ChargeRule>> RuleFamilyAsync(Guid tenantId, ChargeType type, Guid source, CancellationToken ct);
    Task<Page<ChargeRule>> RulesAsync(Guid tenantId, ChargeType? type, Guid? source, ActiveStatus? status,
        DateTimeOffset? effectiveAt, int page, int size, CancellationToken ct);
    Task<PaymentChannel?> MoMoChannelAsync(CancellationToken ct);
    Task<TenantPaymentConfiguration?> ConfigurationAsync(Guid id, Guid tenantId, CancellationToken ct);
    Task<Page<TenantPaymentConfiguration>> ConfigurationsAsync(Guid tenantId, ActiveStatus? status, int page, int size, CancellationToken ct);
    Task<IReadOnlyList<TenantPaymentConfiguration>> DefaultsAsync(Guid tenantId, Guid channelId, CancellationToken ct);
    void AddRule(ChargeRule rule);
    void AddConfiguration(TenantPaymentConfiguration configuration);
    Task SaveAsync(CancellationToken ct);
}
public interface IDevelopmentDataSeeder { Task SeedAsync(bool isDevelopment, bool enabled, CancellationToken ct); }
public enum MoMoEnvironment { Sandbox, Production }
// Internal port only; never an HTTP DTO. References are not credentials and must not be logged.
public sealed record MoMoEndpointConfiguration(MoMoEnvironment Environment, Uri BaseAddress, string? PlatformMerchantReference, string? PlatformSecretReference);
public interface IMoMoConfigurationSource { Task<MoMoEndpointConfiguration> PlatformAsync(CancellationToken ct); }