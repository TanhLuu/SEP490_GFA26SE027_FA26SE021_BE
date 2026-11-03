using BizConnect.BillingPayment.Infrastructure.External;
using BizConnect.BillingPayment.Application.Features.PaymentChannels;
using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations;
using BizConnect.BillingPayment.Application.Features.ChargeRules;

namespace BizConnect.BillingPayment.UnitTests;
public interface IBillingConfigurationStore : IChargeRuleStore, ITenantPaymentConfigurationStore, IReceivingChannelStore
{
}
