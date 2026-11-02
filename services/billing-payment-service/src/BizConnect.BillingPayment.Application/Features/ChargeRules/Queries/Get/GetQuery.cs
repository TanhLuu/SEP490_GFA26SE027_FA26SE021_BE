using BizConnect.BillingPayment.Application.Features.ChargeRules;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.ChargeRules.Queries.Get;
public sealed record GetQuery(Guid TenantId, Guid Id) : IQuery<ChargeRuleView>;
