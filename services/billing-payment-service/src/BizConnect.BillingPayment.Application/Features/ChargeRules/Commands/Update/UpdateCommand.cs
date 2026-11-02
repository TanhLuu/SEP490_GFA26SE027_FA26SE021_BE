using BizConnect.BillingPayment.Application.Features.ChargeRules;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.ChargeRules.Commands.Update;
public sealed record UpdateCommand(Guid TenantId, Guid Id, ChargeRuleUpdate Input) : ICommand<ChargeRuleView>, ITenantMutation;
