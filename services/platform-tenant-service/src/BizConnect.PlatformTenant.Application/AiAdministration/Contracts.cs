using System.ComponentModel.DataAnnotations;

namespace BizConnect.PlatformTenant.Application.AiAdministration;

// AdapterType is validated against the AI Service adapter registry (GET adapters);
// Platform only enforces the code shape. ApiKey is write-only and never echoed.
public sealed record AiProviderRequest(
    [Required, StringLength(128)] string DisplayName,
    [Required, RegularExpression("LOCAL|REMOTE")] string ProviderKind,
    [Required, RegularExpression("^[A-Z0-9_]{1,32}$")] string AdapterType,
    [Required, StringLength(512)] string BaseUrl,
    [StringLength(4096, MinimumLength = 1)] string? ApiKey,
    bool ClearApiKey,
    bool IsEnabled)
{
    public override string ToString() =>
        $"AiProviderRequest {{ DisplayName = {DisplayName}, ProviderKind = {ProviderKind}, AdapterType = {AdapterType}, ApiKey = {(ApiKey is null ? "null" : "[redacted]")}, ClearApiKey = {ClearApiKey}, IsEnabled = {IsEnabled} }}";
}
public sealed record AiAdapterResponse(string Code, string DisplayName, string? DefaultBaseUrl, bool RequiresApiKey,
    bool SupportsStructuredOutput, bool SupportsModelList, bool SupportsEmbeddings = false);
public sealed record AiEntitlementResyncResponse(int Sent, int Failed = 0);
public sealed record AiModelRequest(
    [Required, RegularExpression("^[A-Za-z0-9._:-]{1,64}$")] string ProviderCode,
    [Required, StringLength(128)] string DisplayName,
    [Required, StringLength(128)] string ProviderModelName,
    [Required, RegularExpression("CHAT|EMBEDDING")] string ModelKind,
    [Range(1, int.MaxValue)] int? ContextWindow,
    [Range(1, int.MaxValue)] int? MaxOutputTokens,
    bool IsEnabled);
public sealed record AiProviderResponse(Guid Id, string Code, string DisplayName, string ProviderKind, string AdapterType,
    string BaseUrl, bool CredentialConfigured, DateTimeOffset? CredentialUpdatedAt, bool IsEnabled, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed record AiModelResponse(Guid Id, Guid ProviderId, string Code, string DisplayName, string ProviderModelName,
    string ModelKind, int? ContextWindow, int? MaxOutputTokens, bool IsEnabled, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed record AiTenantModelPolicy(Guid TenantId, IReadOnlyList<BizConnect.PlatformTenant.Domain.Entities.PlanAiModel>? AiModels, Guid? SourcePlanVersionId, DateTimeOffset? EffectiveUntil, BizConnect.PlatformTenant.Application.Tenants.PackageAiTokenPolicy? AiTokenPolicy = null);
public sealed record AiTokenPeriod(DateTimeOffset PeriodStart, DateTimeOffset PeriodEnd, long? Budget, long UsedTokens,
    long ReservedTokens, long? RemainingTokens, bool Unlimited, DateTimeOffset ResetAt);
public sealed record AiModelUsage(string ProviderCode, string ModelCode, string DisplayName, long Requests,
    long Succeeded, long Failed, long InputTokens, long OutputTokens, long TotalTokens);
public sealed record AiTokenUsage(Guid TenantId, AiTokenPeriod Daily, AiTokenPeriod Monthly,
    bool PolicyConfigured = false, IReadOnlyList<AiModelUsage>? Models = null, long AccountedTokensAllTime = 0);

public sealed record AiModelConnectionRequest([Required, RegularExpression("^[A-Za-z0-9._:-]{1,64}$")] string ProviderCode);
public sealed record AiConnectionResponse(bool Success, string Code, string ProviderCode, string? ModelCode, bool? ModelAvailable, DateTimeOffset CheckedAt,
    bool? ModelKindSupported = null);
public sealed record AiAvailableModelsResponse(bool Success, string Code, string ProviderCode, IReadOnlyList<string>? Models);
public sealed record AiStatistics(IReadOnlyList<AiModelUsage> Models, long AccountedTokensAllTime);
public sealed record AiDeletionResponse(bool Deleted);
public interface IAiAdministrationDeletionGuard
{
    Task<bool> IsReferencedAsync(string providerCode, string? modelCode, CancellationToken ct);
}
public enum AiAdminOperation { Statistics, TenantModelPolicy, TestProvider, TestModel, Providers, PutProvider, Models, PutModel, TokenUsage, DeleteProvider, DeleteModel, Adapters, AvailableModels }
public interface IAiAdministrationClient
{
    Task<object> SendAsync(AiAdminOperation operation, string? code, Guid? tenant, object? body, string correlation, CancellationToken ct);
}
public sealed class AiAdministrationFailure(int status, string code) : Exception("AI administration request failed.")
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}
