using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations;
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

public sealed record TenantConfigurationView(Guid TenantPaymentConfigurationId, Guid TenantId, Guid PaymentChannelId, DestinationType DestinationType, string DestinationReference, bool SecretReferenceConfigured, VerificationMethod VerificationMethod, bool IsDefault, ActiveStatus Status, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public interface ITenantPaymentConfigurationStore
{
    Task<T> InTenantTransactionAsync<T>(Guid tenantId, Func<Task<T>> operation, CancellationToken ct);
    Task<TenantPaymentConfiguration?> ConfigurationAsync(Guid id, Guid tenantId, CancellationToken ct);
    Task<Page<TenantPaymentConfiguration>> ConfigurationsAsync(Guid tenantId, ActiveStatus? status, int page, int size, CancellationToken ct);
    Task<IReadOnlyList<TenantPaymentConfiguration>> DefaultsAsync(Guid tenantId, CancellationToken ct);
    void AddConfiguration(TenantPaymentConfiguration configuration);
    Task SaveAsync(CancellationToken ct);
}
