using System.Text.Json.Serialization;
namespace BizConnect.InsightsAudit.Domain.Enums;

[JsonConverter(typeof(InsightsStringEnumConverter<MetricDimensionType>))]
public enum MetricDimensionType { NONE, PACKAGE, INDUSTRY, EVENT_TYPE, OTHER }
