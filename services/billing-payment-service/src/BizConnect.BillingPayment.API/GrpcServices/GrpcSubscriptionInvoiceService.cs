using System.Globalization;
using BizConnect.BillingPayment.API.Security;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.Contracts.Billing.V1;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using CQRS = BizConnect.BillingPayment.Application.Features;

namespace BizConnect.BillingPayment.API.GrpcServices;

[Authorize(AuthenticationSchemes = BillingServiceAuthentication.SchemeName)]
public sealed class GrpcSubscriptionInvoiceService(IMediator mediator) : BillingSubscriptionInvoiceService.BillingSubscriptionInvoiceServiceBase
{
    public override async Task<SubscriptionInvoiceResponse> CreateSubscriptionInvoice(CreateSubscriptionInvoiceRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.SubscriptionId, out var subscriptionId) || subscriptionId == Guid.Empty ||
            !Guid.TryParse(request.TenantId, out var tenantId) || tenantId == Guid.Empty ||
            !Guid.TryParse(request.PlanVersionId, out var planVersionId) || planVersionId == Guid.Empty ||
            !DateTimeOffset.TryParse(request.DueAt, out var dueAt) ||
            !decimal.TryParse(request.Amount, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "INVALID_SUBSCRIPTION_INVOICE_REQUEST"));
        }

        var req = new PlatformSubscriptionInvoiceRequestV1(subscriptionId, tenantId, planVersionId, amount, request.Currency, request.BillingPeriod, request.Operation, dueAt);
        var result = await mediator.Send(new CQRS.PlatformSubscriptionInvoices.Commands.Create.CreateCommand(req), context.CancellationToken);

        var inv = result.Invoice;
        return new SubscriptionInvoiceResponse
        {
            Created = result.Created,
            InvoiceId = inv.InvoiceId.ToString("D"),
            TenantId = inv.TenantId.ToString("D"),
            SourceType = inv.SourceType.ToString(),
            SourceId = inv.SourceId.ToString("D"),
            PayerType = inv.PayerType.ToString(),
            PayerId = inv.PayerId.ToString("D"),
            PayeeType = inv.PayeeType.ToString(),
            PayeeId = inv.PayeeId?.ToString("D") ?? string.Empty,
            DueAt = inv.DueAt?.ToString("O") ?? string.Empty,
            Status = inv.Status.ToString(),
            Amount = inv.TotalAmount.ToString(CultureInfo.InvariantCulture),
            Currency = inv.Currency
        };
    }

    public override async Task<SubscriptionInvoiceDetailResponse> GetSubscriptionInvoiceBySource(GetSubscriptionInvoiceBySourceRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.SubscriptionId, out var subscriptionId) || subscriptionId == Guid.Empty ||
            !Guid.TryParse(request.TenantId, out var tenantId) || tenantId == Guid.Empty)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "INVALID_QUERY"));
        }

        var detail = await mediator.Send(new CQRS.PlatformSubscriptionInvoices.Queries.Get.GetQuery(subscriptionId, tenantId), context.CancellationToken);
        var inv = detail.Invoice;

        var response = new SubscriptionInvoiceDetailResponse
        {
            Invoice = new SubscriptionInvoiceResponse
            {
                Created = false,
                InvoiceId = inv.InvoiceId.ToString("D"),
                TenantId = inv.TenantId.ToString("D"),
                SourceType = inv.SourceType.ToString(),
                SourceId = inv.SourceId.ToString("D"),
                PayerType = inv.PayerType.ToString(),
                PayerId = inv.PayerId.ToString("D"),
                PayeeType = inv.PayeeType.ToString(),
                PayeeId = inv.PayeeId?.ToString("D") ?? string.Empty,
                DueAt = inv.DueAt?.ToString("O") ?? string.Empty,
                Status = inv.Status.ToString(),
                Amount = inv.TotalAmount.ToString(CultureInfo.InvariantCulture),
                Currency = inv.Currency
            }
        };

        foreach (var line in detail.Lines)
        {
            response.Lines.Add(new InvoiceLineItem
            {
                LineId = line.InvoiceLineId.ToString("D"),
                Description = line.DescriptionSnapshot,
                Quantity = line.Quantity.ToString(CultureInfo.InvariantCulture),
                UnitPrice = line.UnitPrice.ToString(CultureInfo.InvariantCulture),
                LineTotal = line.Amount.ToString(CultureInfo.InvariantCulture)
            });
        }

        return response;
    }

    public override async Task<SubscriptionPaymentIntentResponse> CreateSubscriptionPaymentIntent(CreateSubscriptionPaymentIntentRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.SubscriptionId, out var subscriptionId) || subscriptionId == Guid.Empty ||
            !Guid.TryParse(request.TenantId, out var tenantId) || tenantId == Guid.Empty ||
            !Guid.TryParse(request.ClientRequestId, out var clientRequestId) || clientRequestId == Guid.Empty)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "INVALID_PAYMENT_INTENT_REQUEST"));
        }

        var detail = await mediator.Send(new CQRS.PlatformSubscriptionInvoices.Queries.PlatformSource.PlatformSourceQuery(subscriptionId, tenantId), context.CancellationToken);
        var launch = await mediator.Send(new CQRS.PlatformSubscriptionInvoices.Commands.CreatePlatform.CreatePlatformCommand(
            tenantId, subscriptionId, detail.Invoice.InvoiceId, new CreatePaymentIntent(clientRequestId)), context.CancellationToken);

        return new SubscriptionPaymentIntentResponse
        {
            PaymentIntentId = launch.Intent.PaymentIntentId.ToString("D"),
            InvoiceId = launch.Intent.InvoiceId.ToString("D"),
            ClientRequestId = launch.Intent.ClientRequestId.ToString("D"),
            RequestedAmount = launch.Intent.RequestedAmount.ToString(CultureInfo.InvariantCulture),
            Currency = launch.Intent.Currency,
            Status = launch.Intent.Status.ToString(),
            PayUrl = launch.PayUrl ?? string.Empty
        };
    }
}
