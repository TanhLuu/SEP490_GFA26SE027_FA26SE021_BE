using System.Text.Json.Serialization;
namespace BizConnect.InsightsAudit.Domain.Enums;

[JsonConverter(typeof(InsightsStringEnumConverter<AuditCategory>))]
public enum AuditCategory { SECURITY, BUSINESS, ADMIN, PAYMENT, PRIVILEGED_ACCESS }
