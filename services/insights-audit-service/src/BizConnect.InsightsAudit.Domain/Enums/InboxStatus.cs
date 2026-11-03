using System.Text.Json.Serialization;
namespace BizConnect.InsightsAudit.Domain.Enums;

[JsonConverter(typeof(InsightsStringEnumConverter<InboxStatus>))]
public enum InboxStatus { PENDING, PROCESSED, FAILED }
