using BizConnect.BillingPayment.Application.Features.PaymentChannels;
using MediatR;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using static BizConnect.BillingPayment.Application.Common.BillingConfigurationRules;

namespace BizConnect.BillingPayment.Application.Features.PaymentChannels.Queries.Available;
public sealed record AvailableQuery(Guid TenantId) : IRequest<IReadOnlyList<PaymentChannelView>>;
public sealed class AvailableQueryHandler(IReceivingChannelStore storeReceivingChannelStore, IBillingActor actor) : IRequestHandler<AvailableQuery, IReadOnlyList<PaymentChannelView>>
{
    public async Task<IReadOnlyList<PaymentChannelView>> Handle(AvailableQuery command, CancellationToken ct)
    {
        var tenantId = command.TenantId;
        actor.Association(tenantId);
        return (await storeReceivingChannelStore.ChannelsAsync(ct)).Where(ConfigurationRules.SupportedChannel).Select(c => new PaymentChannelView(c.PaymentChannelId, c.Code, c.ProviderCode, c.ChannelType, c.DisplayName, c.Status)).ToArray();
    }
}
