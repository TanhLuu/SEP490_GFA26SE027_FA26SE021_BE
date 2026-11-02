using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Configuration;

namespace BizConnect.BillingPayment.Application.Features.ChargeRules.Commands.Update;

public sealed record UpdateCommand(
    Guid TenantId,
    Guid Id,
    ChargeRuleUpdate Input) : ICommand<ChargeRuleView>, ITenantMutation;
