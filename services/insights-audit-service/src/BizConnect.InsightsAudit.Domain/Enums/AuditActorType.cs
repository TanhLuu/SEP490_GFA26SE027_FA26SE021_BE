using System.Text.Json.Serialization;
namespace BizConnect.InsightsAudit.Domain.Enums;

[JsonConverter(typeof(InsightsStringEnumConverter<AuditActorType>))]
public enum AuditActorType { ACCOUNT, SYSTEM, PROVIDER }
