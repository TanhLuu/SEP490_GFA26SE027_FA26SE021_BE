using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Configuration;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.ChargeRules.Commands.Activate;

public sealed record ActivateCommand(
    Guid TenantId,
    Guid Id,
    bool Active) : ICommand<ChargeRuleView>;
