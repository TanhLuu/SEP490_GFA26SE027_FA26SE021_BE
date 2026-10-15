using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using MediatR;

namespace BizConnect.BillingPayment.Application.Configuration;

public interface IPaymentChannelAdministrationStore
{
    Task<IReadOnlyList<PaymentChannel>> ListAsync(CancellationToken ct);
    Task<T> InGlobalTransactionAsync<T>(Func<Task<T>> action, CancellationToken ct);
    Task SaveAsync(CancellationToken ct);
}

public sealed record ListPaymentChannelsQuery : IRequest<IReadOnlyList<PaymentChannelView>>;
public sealed record SetPaymentChannelCommand(Guid ChannelId, bool Active) : IRequest<PaymentChannelView>;

public sealed class PaymentChannelAdministration(IBillingActor actor, IPaymentChannelAdministrationStore store, IMerchantReadiness? readiness = null)
    : IRequestHandler<ListPaymentChannelsQuery, IReadOnlyList<PaymentChannelView>>,
      IRequestHandler<SetPaymentChannelCommand, PaymentChannelView>
{
    private void Authorize()
    {
        BillingActor.Require(actor.Identity is not null, 401, "UNAUTHENTICATED");
        var identity = actor.Identity!;
        BillingActor.Require(identity.RoleKind == "SYSTEM" && identity.RoleCode == "SUPER_ADMIN"
            && identity.ScopeType == "PLATFORM" && identity.ScopeId is null, 403, "PAYMENT_CHANNEL_ADMIN_FORBIDDEN");
    }
    private static PaymentChannelView View(PaymentChannel c) =>
        new(c.PaymentChannelId, c.Code, c.ProviderCode, c.ChannelType, c.DisplayName, c.Status);

    public async Task<IReadOnlyList<PaymentChannelView>> Handle(ListPaymentChannelsQuery request, CancellationToken ct)
    {
        Authorize();
        return (await store.ListAsync(ct)).Where(ConfigurationRules.SupportedChannel).Select(View).ToArray();
    }
    public Task<PaymentChannelView> Handle(SetPaymentChannelCommand request, CancellationToken ct)
    {
        Authorize();
        BillingActor.Require(request.ChannelId != Guid.Empty, 400, "INVALID_PAYMENT_CHANNEL_ID");
        // One shared lock serializes provider switches across every service instance.
        return store.InGlobalTransactionAsync(async () =>
        {
            var channels = await store.ListAsync(ct);
            var selected = channels.SingleOrDefault(c => c.PaymentChannelId == request.ChannelId)
                ?? throw new BillingException(404, "PAYMENT_CHANNEL_NOT_FOUND");
            BillingActor.Require(ConfigurationRules.SupportedChannel(selected), 409, "PAYMENT_CHANNEL_UNSUPPORTED");
            if (request.Active && readiness is not null) await readiness.PlatformAsync(selected.ProviderCode, ct);
            if (request.Active)
                foreach (var channel in channels) channel.Status = ActiveStatus.INACTIVE;
            selected.Status = request.Active ? ActiveStatus.ACTIVE : ActiveStatus.INACTIVE;
            await store.SaveAsync(ct);
            return View(selected);
        }, ct);
    }
}
