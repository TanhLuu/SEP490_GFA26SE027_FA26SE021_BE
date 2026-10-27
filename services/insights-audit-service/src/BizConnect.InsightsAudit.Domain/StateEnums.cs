using System.Text.Json;
using System.Text.Json.Serialization;
namespace BizConnect.InsightsAudit.Domain;

// Preserve string wire contracts even for nested payloads serialized with default options.
public sealed class InsightsStringEnumConverter<T>() : JsonStringEnumConverter<T>(null, false) where T : struct, Enum;

[JsonConverter(typeof(InsightsStringEnumConverter<EngagementJobStatus>))]
public enum EngagementJobStatus { QUEUED, RUNNING, SUCCEEDED, FAILED }

[JsonConverter(typeof(InsightsStringEnumConverter<RationaleSource>))]
public enum RationaleSource { AI, RULES }

[JsonConverter(typeof(InsightsStringEnumConverter<ExportJobStatus>))]
public enum ExportJobStatus { QUEUED, PROCESSING, READY, FAILED, EXPIRED }

[JsonConverter(typeof(InsightsStringEnumConverter<AuditCategory>))]
public enum AuditCategory { SECURITY, BUSINESS, ADMIN, PAYMENT, PRIVILEGED_ACCESS }

[JsonConverter(typeof(InsightsStringEnumConverter<AuditActorType>))]
public enum AuditActorType { ACCOUNT, SYSTEM, PROVIDER }

[JsonConverter(typeof(InsightsStringEnumConverter<MetricDimensionType>))]
public enum MetricDimensionType { NONE, PACKAGE, INDUSTRY, EVENT_TYPE, OTHER }

[JsonConverter(typeof(InsightsStringEnumConverter<InboxStatus>))]
public enum InboxStatus { PENDING, PROCESSED, FAILED }
