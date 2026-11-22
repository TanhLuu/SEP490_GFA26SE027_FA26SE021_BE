using System.Text.Json.Serialization;
namespace BizConnect.InsightsAudit.Domain.Enums;

[JsonConverter(typeof(InsightsStringEnumConverter<EngagementJobStatus>))]
public enum EngagementJobStatus { QUEUED, RUNNING, SUCCEEDED, FAILED }
