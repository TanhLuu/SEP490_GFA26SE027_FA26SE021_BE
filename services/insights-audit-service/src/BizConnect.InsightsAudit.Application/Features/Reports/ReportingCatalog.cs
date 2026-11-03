using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.Application.Features.Reports;

public static class ReportingCatalog
{
    public sealed record Definition(string Code, string Family, string Producer, string Unit, string Semantics);
    public static readonly Definition[] Definitions = [
        new("MEMBERSHIP_ACTIVE", "MEMBERSHIP", "company-membership-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("MEMBERSHIP_SUSPENDED", "MEMBERSHIP", "company-membership-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("MEMBERSHIP_CREATED", "MEMBERSHIP", "company-membership-service", "COUNT", "CREATED_IN_PERIOD"),
        new("EVENT_TOTAL", "EVENT_AND_COMMUNICATION", "community-event-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("EVENT_CREATED", "EVENT_AND_COMMUNICATION", "community-event-service", "COUNT", "CREATED_IN_PERIOD"),
        new("REGISTRATION_CONFIRMED", "EVENT_AND_COMMUNICATION", "community-event-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("ATTENDANCE_RECORDED", "EVENT_AND_COMMUNICATION", "community-event-service", "COUNT", "RECORDED_IN_PERIOD"),
        new("CONTENT_PUBLISHED", "EVENT_AND_COMMUNICATION", "community-event-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("SURVEY_RESPONSES", "EVENT_AND_COMMUNICATION", "community-event-service", "COUNT", "RECORDED_IN_PERIOD"),
        new("BUSINESS_NEEDS", "TRADE_PROMOTION", "b2b-networking-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("CONNECTIONS", "TRADE_PROMOTION", "b2b-networking-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("MEETINGS", "TRADE_PROMOTION", "b2b-networking-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("INVOICE_PAID", "PAYMENT", "billing-payment-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("INVOICE_UNPAID", "PAYMENT", "billing-payment-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("PAYMENT_COLLECTED", "PAYMENT", "billing-payment-service", "AMOUNT", "SUCCEEDED_IN_PERIOD_GROSS_NOT_REVENUE")
    ];
    public static readonly string[] Families = ["MEMBERSHIP","EVENT_AND_COMMUNICATION","TRADE_PROMOTION","PAYMENT"];
    /// <summary>Owner services that publish daily metric snapshots, always per association.</summary>
    public static readonly string[] SnapshotProducers = Definitions.Select(x => x.Producer).Distinct().ToArray();
    public static Definition DefinitionFor(string code) => Definitions.SingleOrDefault(x => x.Code == code) ?? throw new InsightsFailure(400,"METRIC_NOT_SUPPORTED");
    public static void Validate(string code, PeriodFilter period)
    { ReportingRules.Require(Families.Contains(code),"REPORT_NOT_SUPPORTED"); ReportingRules.Period(period.Start,period.End); }
}
