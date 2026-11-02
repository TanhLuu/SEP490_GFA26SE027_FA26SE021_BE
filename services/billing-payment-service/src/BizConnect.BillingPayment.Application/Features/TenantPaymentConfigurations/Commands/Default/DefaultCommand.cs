using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Configuration;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Default;

public sealed record DefaultCommand(
    Guid TenantId,
    Guid Id) : ICommand<TenantConfigurationView>, ITenantMutation;
