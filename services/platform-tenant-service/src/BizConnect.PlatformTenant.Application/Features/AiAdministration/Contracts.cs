using System.ComponentModel.DataAnnotations;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration;
// Providers are self-hosted model servers reached by base URL; AI validates the address.
/// <summary>MaxConcurrency: requests the model server runs at once, the same as its OLLAMA_NUM_PARALLEL.</summary>
public sealed record AiProviderRequest([Required, StringLength(128)] string DisplayName, [Required, StringLength(512)] string BaseUrl, bool IsEnabled, [Range(1, 16)] int MaxConcurrency = 1);
public sealed record AiModelRequest([Required, RegularExpression("^[A-Za-z0-9._:-]{1,64}$")] string ProviderCode, [Required, StringLength(128)] string DisplayName, [Required, StringLength(128)] string ProviderModelName, [Required, RegularExpression("CHAT|EMBEDDING")] string ModelKind, [Range(1, int.MaxValue)] int? ContextWindow, [Range(1, int.MaxValue)] int? MaxOutputTokens, bool IsEnabled);
public sealed record AiProviderResponse(Guid Id, string Code, string DisplayName, string BaseUrl, bool IsEnabled, int MaxConcurrency);
public sealed record AiModelResponse(Guid Id, Guid ProviderId, string Code, string DisplayName, string ProviderModelName, string ModelKind, int? ContextWindow, int? MaxOutputTokens, bool IsEnabled);
public sealed record AiTenantUsage(Guid TenantId, DateTimeOffset PeriodStart, DateTimeOffset PeriodEnd, long AnalysesUsed, long AnalysesLimit, long AnalysesRemaining);
// Super Admin statistics table: one page of associations with this month's AI use (Vietnam calendar month).
public sealed record AiTenantIds(IReadOnlyList<Guid> TenantIds);
public sealed record AiTenantMonthUsage(Guid TenantId, long AnalysesUsed, long? AnalysesLimit);
public sealed record AiTenantsUsage(IReadOnlyList<AiTenantMonthUsage> Tenants);
/// <summary>ChatQuestionsUsed is null when the association's member questions could not be read (Company unavailable).</summary>
public sealed record AiTenantUsageRow(Guid TenantId, string LegalName, BizConnect.PlatformTenant.Domain.Enums.TenantStatus Status,
    long? ChatQuestionsUsed, long AnalysesUsed, long? AnalysesLimit);
public sealed record AiTenantUsagePage(IReadOnlyList<AiTenantUsageRow> Items, int Page, int PageSize, int TotalCount, int TotalPages,
    DateTimeOffset PeriodStart);
public sealed record AiModelConnectionRequest([Required, RegularExpression("^[A-Za-z0-9._:-]{1,64}$")] string ProviderCode);
public sealed record AiConnectionResponse(bool Success, string Code, bool? ModelKindSupported = null);
public sealed record AiAvailableModelsResponse(bool Success, IReadOnlyList<string>? Models);
public sealed record AiRuntimeReference([Required, RegularExpression("^[A-Za-z0-9._:-]{1,64}$")] string ProviderCode,
    [Required, RegularExpression("^[A-Za-z0-9._:-]{1,64}$")] string ModelCode);
public sealed record AiRuntimeSelectionRequest([Required] AiRuntimeReference Chat, [Required] AiRuntimeReference Embedding,
    [Required, RegularExpression("^[0-9a-f]{64}$")] string ExpectedVersion, bool EmbeddingReindexConfirmed = false);
public sealed record AiRuntimeModel(string ProviderCode, string ModelCode, string DisplayName);
public sealed record AiRuntimeStatus(bool Configured, string Code, AiRuntimeModel? Chat, AiRuntimeModel? Embedding, string Version, string? DefaultProviderBaseUrl = null);
public sealed record AiDeletionResponse(bool Deleted);

// The member non-renewal classifier (Logistic Regression). Threshold is the one suggested by training; the shared threshold
// the Super Admin chooses is kept by Insights with the evaluation schedule.
public sealed record AiThresholdPoint(double Threshold, double Precision, double Recall, double F1, double FlaggedShare);
public sealed record AiEngagementModelResponse(string ModelVersion, string Source, bool Synthetic, DateTimeOffset TrainedAt,
    double Threshold, IReadOnlyList<AiThresholdPoint> ThresholdCurve,
    IReadOnlyDictionary<string, System.Text.Json.JsonElement> Metrics,
    IReadOnlyDictionary<string, double> Parameters, int TrainingRows, int PositiveRows);
public interface IAiAdministrationClient
{
    Task<object> SendAsync(AiAdminOperation operation, string? code, Guid? tenant, object? body, string correlation, CancellationToken ct);
}
