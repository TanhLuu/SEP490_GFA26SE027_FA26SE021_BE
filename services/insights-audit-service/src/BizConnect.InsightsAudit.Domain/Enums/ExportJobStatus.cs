using System.Text.Json.Serialization;
namespace BizConnect.InsightsAudit.Domain.Enums;

[JsonConverter(typeof(InsightsStringEnumConverter<ExportJobStatus>))]
public enum ExportJobStatus { QUEUED, PROCESSING, READY, FAILED, EXPIRED }
