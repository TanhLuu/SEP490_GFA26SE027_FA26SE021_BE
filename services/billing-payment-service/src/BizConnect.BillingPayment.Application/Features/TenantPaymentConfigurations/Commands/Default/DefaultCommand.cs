using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Default;
public sealed record DefaultCommand(Guid TenantId, Guid Id) : ICommand<TenantConfigurationView>, ITenantMutation;
