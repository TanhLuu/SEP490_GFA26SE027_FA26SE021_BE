using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Configuration;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Activate;

public sealed record ActivateCommand(
    Guid TenantId,
    Guid Id,
    bool Active) : ICommand<TenantConfigurationView>, ITenantMutation;
