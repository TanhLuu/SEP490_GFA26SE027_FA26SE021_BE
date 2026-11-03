using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Queries.List;
public sealed record ListQuery(Guid TenantId, ActiveStatus? Status, int Page, int Size) : IQuery<Page<TenantConfigurationView>>;
