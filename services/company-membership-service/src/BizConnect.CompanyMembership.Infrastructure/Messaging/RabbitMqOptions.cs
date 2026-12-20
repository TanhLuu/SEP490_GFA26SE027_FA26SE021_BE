using Microsoft.Extensions.Configuration;

using BizConnect.Messaging;

namespace BizConnect.CompanyMembership.Infrastructure.Messaging;
// Secrets are externally injected. Never serialize or log this object.
// Shared connection rules live in BizConnect.Messaging.RabbitMqOptionsBase.
public sealed class RabbitMqOptions : RabbitMqOptionsBase
{
    public const string EventType = "billing.invoice.status_changed.v1";
    public string Exchange { get; set; } = "bizconnect.events.v1";
    public string Queue { get; set; } = "company-membership.billing-events.v1";
    public string DeadLetterExchange { get; set; } = "bizconnect.dlx.v1";
    public string DeadLetterQueue { get; set; } = "company-membership.billing-events.dlq.v1";
    public string BillingPublisherUser { get; set; } = "";
    public ushort Prefetch { get; set; } = 1;

    public RabbitMqOptions() => ConnectionName = "company-membership-service";

    public bool Valid(string environment) =>
        ConnectionValid(environment) &&
        ValidName(BillingPublisherUser, 100) && BillingPublisherUser != "guest" &&
        Exchange == "bizconnect.events.v1" && DeadLetterExchange == "bizconnect.dlx.v1" &&
        Queue == "company-membership.billing-events.v1" && DeadLetterQueue == "company-membership.billing-events.dlq.v1" &&
        Prefetch is >= 1 and <= 32;

    public static RabbitMqOptions Read(IConfiguration config) => ReadSection<RabbitMqOptions>(config);
}
