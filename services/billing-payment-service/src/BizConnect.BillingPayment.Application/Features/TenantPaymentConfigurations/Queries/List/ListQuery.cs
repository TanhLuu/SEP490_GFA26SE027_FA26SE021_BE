using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Queries.List;

public sealed record ListQuery(
    Guid TenantId,
    ActiveStatus? Status,
    int Page,
    int Size) : IQuery<Page<TenantConfigurationView>>;
