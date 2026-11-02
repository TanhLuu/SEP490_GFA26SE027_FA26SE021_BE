using MediatR;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using static BizConnect.BillingPayment.Application.Features.Payments.PaymentProviderRules;

namespace BizConnect.BillingPayment.Application.Features.PayOsWebhook.Commands.Webhook;
public sealed class WebhookCommandHandler(MediatR.IMediator mediator, IPaymentStore storePaymentStore, IPayOsClient payOs, TimeProvider clock, MediatR.IMediator destinations) : IRequestHandler<WebhookCommand, MediatR.Unit>
{
    public async Task<MediatR.Unit> Handle(WebhookCommand command, CancellationToken ct)
    {
        var data = command.Data;
        var signature = command.Signature;
        long orderCode = 0;
        BillingActor.Require(data.ValueKind == JsonValueKind.Object && signature is { Length: 64 } && data.TryGetProperty("orderCode", out var code) && code.ValueKind == JsonValueKind.Number && code.TryGetInt64(out orderCode) && orderCode > 0, 400, "INVALID_PAYOS_WEBHOOK");
        var intent = await storePaymentStore.ByOrderAsync(orderCode.ToString(CultureInfo.InvariantCulture), ct);
        if (intent is null || await destinations.Send(new BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentDestinationProvider.PaymentDestinationProviderQuery(intent), ct) != PaymentProvider.PAYOS)
            return MediatR.Unit.Value;
        var destination = await destinations.Send(new BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentDestinationResolve.PaymentDestinationResolveQuery(intent), ct);
        if (!await payOs.VerifyWebhookAsync(destination, data, signature, ct))
            throw new BillingException(401, "PAYOS_WEBHOOK_SIGNATURE_INVALID");
        var state = await payOs.QueryAsync(destination, orderCode, ct);
        await mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentSettle.PaymentSettleCommand(intent.ClientRequestId, VerifiedPayment.FromPayOs(destination.ClientId, state), true), ct);
        return MediatR.Unit.Value;
    }
}
