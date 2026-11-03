using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations;
using BizConnect.BillingPayment.Application.Common;
using MediatR;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using static BizConnect.BillingPayment.Application.Common.BillingConfigurationRules;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Queries.List;
public sealed class ListQueryHandler(ITenantPaymentConfigurationStore storeTenantPaymentConfigurationStore, IBillingActor actor) : IRequestHandler<ListQuery, Page<TenantConfigurationView>>
{
    public async Task<Page<TenantConfigurationView>> Handle(ListQuery command, CancellationToken ct)
    {
        var tenantId = command.TenantId;
        var status = command.Status;
        var page = command.Page;
        var size = command.Size;
        actor.Association(tenantId);
        PageAndStatus(page, size, status);
        var result = await storeTenantPaymentConfigurationStore.ConfigurationsAsync(tenantId, status, page, size, ct);
        return new(result.Items.Select(View).ToArray(), result.PageNumber, result.PageSize, result.Total);
    }
}
