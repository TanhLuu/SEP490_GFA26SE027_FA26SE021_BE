using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Deactivate;
public sealed record DeactivateCommand(Guid TenantId, Guid Id, bool Active) : ICommand<TenantConfigurationView>, ITenantMutation;
