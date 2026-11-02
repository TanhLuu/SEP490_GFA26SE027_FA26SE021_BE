using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Configuration;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Update;

public sealed record UpdateCommand(
    Guid TenantId,
    Guid Id,
    TenantConfigurationUpdate Input) : ICommand<TenantConfigurationView>, ITenantMutation;
