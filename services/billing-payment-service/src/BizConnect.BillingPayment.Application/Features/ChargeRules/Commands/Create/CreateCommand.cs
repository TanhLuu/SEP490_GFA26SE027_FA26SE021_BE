using BizConnect.BillingPayment.Application.Features.ChargeRules;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.ChargeRules.Commands.Create;
public sealed record CreateCommand(ChargeRuleCreate Input) : ICommand<ChargeRuleView>;
