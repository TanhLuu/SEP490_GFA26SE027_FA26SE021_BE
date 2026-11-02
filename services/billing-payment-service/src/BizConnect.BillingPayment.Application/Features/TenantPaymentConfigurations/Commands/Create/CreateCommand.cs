using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Create;
public sealed record CreateCommand(TenantConfigurationCreate Input) : ICommand<TenantConfigurationView>;
