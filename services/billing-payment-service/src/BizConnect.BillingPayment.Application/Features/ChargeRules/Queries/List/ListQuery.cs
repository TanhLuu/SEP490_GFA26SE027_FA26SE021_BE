using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.ChargeRules.Queries.List;

public sealed record ListQuery(
    Guid TenantId,
    ChargeType? Type,
    Guid? Source,
    ActiveStatus? Status,
    DateTimeOffset? EffectiveAt,
    int Page,
    int Size) : IQuery<Page<ChargeRuleView>>;
