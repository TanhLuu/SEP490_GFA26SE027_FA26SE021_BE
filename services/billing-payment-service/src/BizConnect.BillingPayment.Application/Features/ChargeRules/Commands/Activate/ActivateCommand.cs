using BizConnect.BillingPayment.Application.Features.ChargeRules;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.ChargeRules.Commands.Activate;
public sealed record ActivateCommand(Guid TenantId, Guid Id, bool Active) : ICommand<ChargeRuleView>, ITenantMutation;
