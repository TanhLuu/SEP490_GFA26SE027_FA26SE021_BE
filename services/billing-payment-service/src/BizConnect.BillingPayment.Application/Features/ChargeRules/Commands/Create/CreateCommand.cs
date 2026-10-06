using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Configuration;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.ChargeRules.Commands.Create;

public sealed record CreateCommand(
    ChargeRuleCreate Input) : ICommand<ChargeRuleView>;
