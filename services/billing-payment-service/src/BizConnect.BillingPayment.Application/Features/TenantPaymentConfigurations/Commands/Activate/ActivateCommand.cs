using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Activate;
public sealed record ActivateCommand(Guid TenantId, Guid Id, bool Active) : ICommand<TenantConfigurationView>, ITenantMutation;
