using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations;
using MediatR;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using static BizConnect.BillingPayment.Application.Common.BillingConfigurationRules;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Queries.Get;
public sealed class GetQueryHandler(MediatR.IMediator mediator, IBillingActor actor) : IRequestHandler<GetQuery, TenantConfigurationView>
{
    public async Task<TenantConfigurationView> Handle(GetQuery command, CancellationToken ct)
    {
        var tenantId = command.TenantId;
        var id = command.Id;
        actor.Association(tenantId);
        return View(await mediator.Send(new BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Queries.BillingConfigurationConfiguration.BillingConfigurationConfigurationQuery(tenantId, id), ct));
    }
}
