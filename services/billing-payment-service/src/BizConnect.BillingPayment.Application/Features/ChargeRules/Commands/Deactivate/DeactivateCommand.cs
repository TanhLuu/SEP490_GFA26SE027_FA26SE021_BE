using BizConnect.BillingPayment.Application.Features.ChargeRules;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.ChargeRules.Commands.Deactivate;
public sealed record DeactivateCommand(Guid TenantId, Guid Id, bool Active) : ICommand<ChargeRuleView>, ITenantMutation;
