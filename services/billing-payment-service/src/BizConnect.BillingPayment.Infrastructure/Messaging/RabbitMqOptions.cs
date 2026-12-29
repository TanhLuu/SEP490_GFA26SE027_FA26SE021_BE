using Microsoft.Extensions.Configuration;

using BizConnect.Messaging;

namespace BizConnect.BillingPayment.Infrastructure.Messaging;
// Operational secrets are externally injected; never serialize or log this object.
// Shared connection rules live in BizConnect.Messaging.RabbitMqOptionsBase; this service only publishes.
public sealed class RabbitMqOptions : RabbitMqOptionsBase
{
    public const string EventExchange = "bizconnect.events.v1";
    public const string DeadLetterExchange = "bizconnect.dlx.v1";

    public RabbitMqOptions() => ConnectionName = "billing-payment-service";

    public bool Valid(string environment) => ConnectionValid(environment);

    public static RabbitMqOptions Read(IConfiguration configuration) => ReadSection<RabbitMqOptions>(configuration);
}
