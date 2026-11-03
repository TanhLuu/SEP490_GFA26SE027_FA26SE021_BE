using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Queries.Get;
public sealed record GetQuery(Guid TenantId, Guid Id) : IQuery<TenantConfigurationView>;
