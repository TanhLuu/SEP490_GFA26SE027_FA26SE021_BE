using System.Text.Json.Serialization;
namespace BizConnect.InsightsAudit.Domain.Enums;

/// <summary>Result of the member non-renewal classifier; a prompt to look closer, never a judgement of intent.</summary>
[JsonConverter(typeof(InsightsStringEnumConverter<EngagementClassification>))]
public enum EngagementClassification { NEEDS_ATTENTION, NORMAL, INSUFFICIENT_DATA }
