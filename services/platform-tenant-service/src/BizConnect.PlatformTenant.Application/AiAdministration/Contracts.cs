using System.ComponentModel.DataAnnotations;

namespace BizConnect.PlatformTenant.Application.AiAdministration;

public sealed record AiProviderRequest(
    [Required, StringLength(128)] string DisplayName,
    [Required, RegularExpression("LOCAL|REMOTE")] string ProviderKind,
    [Required, RegularExpression("OPENAI_COMPATIBLE")] string AdapterType,
    [Required, StringLength(512)] string BaseUrl,
    [StringLength(255), RegularExpression("^env://[A-Za-z_][A-Za-z0-9_]{0,248}$")] string? SecretReference,
    bool IsEnabled);
public sealed record AiModelRequest(
    [Required, RegularExpression("^[A-Za-z0-9._:-]{1,64}$")] string ProviderCode,
    [Required, StringLength(128)] string DisplayName,
    [Required, StringLength(128)] string ProviderModelName,
    [Required, RegularExpression("CHAT|EMBEDDING")] string ModelKind,
    [Range(1, int.MaxValue)] int? ContextWindow,
    [Range(1, int.MaxValue)] int? MaxOutputTokens,
    bool IsEnabled);
public sealed record AiTenantRequest(
    [Required, RegularExpression("^[A-Za-z0-9._:-]{1,64}$")] string DefaultProviderCode,
    [Required, RegularExpression("^[A-Za-z0-9._:-]{1,64}$")] string DefaultModelCode,
    bool IsEnabled,
    [Range(1, int.MaxValue)] int? MaxOutputTokens,
    [Range(typeof(long), "1", "9223372036854775807")] long? DailyTotalTokenBudget,
    [Range(typeof(long), "1", "9223372036854775807")] long? MonthlyTotalTokenBudget);
public sealed record AiProviderResponse(Guid Id, string Code, string DisplayName, string ProviderKind, string AdapterType,
    string BaseUrl, string? SecretReference, bool IsEnabled, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed record AiModelResponse(Guid Id, Guid ProviderId, string Code, string DisplayName, string ProviderModelName,
    string ModelKind, int? ContextWindow, int? MaxOutputTokens, bool IsEnabled, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed record AiTenantResponse(Guid TenantId, string? DefaultProviderCode, string? DefaultModelCode, bool IsEnabled,
    int? MaxOutputTokens, long? DailyTotalTokenBudget, long? MonthlyTotalTokenBudget, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed record AiTokenPeriod(DateTimeOffset PeriodStart, DateTimeOffset PeriodEnd, long? Budget, long UsedTokens,
    long ReservedTokens, long? RemainingTokens, bool Unlimited, DateTimeOffset ResetAt);
public sealed record AiTokenUsage(Guid TenantId, AiTokenPeriod Daily, AiTokenPeriod Monthly);

public enum AiAdminOperation { Providers, PutProvider, Models, PutModel, Tenant, PutTenant, TokenUsage }
public interface IAiAdministrationClient
{
    Task<object> SendAsync(AiAdminOperation operation, string? code, Guid? tenant, object? body, string correlation, CancellationToken ct);
}
public sealed class AiAdministrationFailure(int status, string code) : Exception("AI administration request failed.")
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}
