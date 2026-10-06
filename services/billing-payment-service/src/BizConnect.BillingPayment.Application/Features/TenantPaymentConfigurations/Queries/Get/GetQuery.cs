using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Configuration;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Queries.Get;

public sealed record GetQuery(
    Guid TenantId,
    Guid Id) : IQuery<TenantConfigurationView>;
