using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.Application.Features.Reports;

public static class ReportingCatalog
{
    public sealed record Definition(string Code, string Producer, string Unit, string Semantics);
    public static readonly Definition[] Definitions = [
        new("MEMBERSHIP_ACTIVE", "company-membership-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("MEMBERSHIP_SUSPENDED", "company-membership-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("MEMBERSHIP_CREATED", "company-membership-service", "COUNT", "CREATED_IN_PERIOD"),
        new("BUSINESS_NEEDS", "b2b-networking-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("CONNECTIONS", "b2b-networking-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("MEETINGS", "b2b-networking-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("INVOICE_PAID", "billing-payment-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("INVOICE_UNPAID", "billing-payment-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("PAYMENT_COLLECTED", "billing-payment-service", "AMOUNT", "SUCCEEDED_IN_PERIOD_GROSS_NOT_REVENUE")
    ];
    /// <summary>Owner services that publish daily metric snapshots, always per association.</summary>
    public static readonly string[] SnapshotProducers = Definitions.Select(x => x.Producer).Distinct().ToArray();
    public static Definition DefinitionFor(string code) => Definitions.SingleOrDefault(x => x.Code == code) ?? throw new InsightsFailure(InsightsFailureKind.Invalid,"METRIC_NOT_SUPPORTED");
}
