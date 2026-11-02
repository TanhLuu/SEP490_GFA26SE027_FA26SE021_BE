using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Configuration;

namespace BizConnect.BillingPayment.Application.Features.ChargeRules.Commands.Deactivate;

public sealed record DeactivateCommand(
    Guid TenantId,
    Guid Id,
    bool Active) : ICommand<ChargeRuleView>, ITenantMutation;
