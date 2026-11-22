using BizConnect.BillingPayment.Application.Features.Invoices;
using System.Globalization;
using BizConnect.BillingPayment.API.Security;
using BizConnect.Contracts.Billing.V1;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using CQRS = BizConnect.BillingPayment.Application.Features;

namespace BizConnect.BillingPayment.API.GrpcServices;
[Authorize(AuthenticationSchemes = BillingServiceAuthentication.SchemeName)]
public sealed class GrpcMembershipFeeService(IMediator mediator) : BillingMembershipFeeService.BillingMembershipFeeServiceBase
{
    public override async Task<MembershipFeeInvoiceResponse> CreateMembershipFeeInvoice(CreateMembershipFeeInvoiceRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.TenantId, out var tenantId) || tenantId == Guid.Empty || !Guid.TryParse(request.ObligationId, out var obligationId) || obligationId == Guid.Empty || !Guid.TryParse(request.CompanyId, out var companyId) || companyId == Guid.Empty || !Guid.TryParse(request.PackageId, out var packageId) || packageId == Guid.Empty || !DateTimeOffset.TryParse(request.DueAt, out var dueAt))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "INVALID_MEMBERSHIP_FEE_REQUEST"));
        }

        if (!Guid.TryParse(request.PackageVersionId, out var versionId) || versionId == Guid.Empty || !decimal.TryParse(request.Amount, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) || request.BillingCycle is not ("MONTHLY" or "YEARLY"))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "INVALID_MEMBERSHIP_PACKAGE_PRICE"));

        decimal? discount = null;
        Guid? promotionId = null;
        if (!string.IsNullOrEmpty(request.DiscountAmount))
        {
            if (!decimal.TryParse(request.DiscountAmount, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedDiscount) || !Guid.TryParse(request.PromotionId, out var parsedPromotion))
                throw new RpcException(new Status(StatusCode.InvalidArgument, "INVALID_MEMBERSHIP_DISCOUNT"));
            discount = parsedDiscount;
            promotionId = parsedPromotion;
        }

        var req = new MembershipFeeInvoiceRequestV1
        {
            TenantId = tenantId,
            MembershipFeeObligationId = obligationId,
            CompanyId = companyId,
            MembershipPackageId = packageId,
            DueAt = dueAt,
            PackageVersionId = versionId,
            Amount = amount,
            BillingCycle = request.BillingCycle,
            DiscountAmount = discount,
            PromotionId = promotionId,
            DiscountDescription = string.IsNullOrEmpty(request.DiscountDescription) ? null : request.DiscountDescription,
            PackageName = string.IsNullOrEmpty(request.PackageName) ? null : request.PackageName
        };
        var outcome = await mediator.Send(new CQRS.MembershipFeeInvoices.Commands.Create.CreateCommand(req), context.CancellationToken);
        var inv = outcome.Invoice;
        return new MembershipFeeInvoiceResponse
        {
            Created = outcome.Created,
            InvoiceId = inv.InvoiceId.ToString("D"),
            InvoiceNumber = inv.InvoiceNumber,
            TenantId = inv.TenantId.ToString("D"),
            SourceType = inv.SourceType.ToString(),
            SourceId = inv.SourceId.ToString("D"),
            PayerType = inv.PayerType.ToString(),
            PayerId = inv.PayerId.ToString("D"),
            PayeeType = inv.PayeeType.ToString(),
            PayeeId = inv.PayeeId?.ToString("D") ?? string.Empty,
            DueAt = inv.DueAt?.ToString("O") ?? string.Empty,
            Status = inv.Status.ToString(),
            TotalAmount = inv.TotalAmount.ToString(CultureInfo.InvariantCulture),
            DiscountAmount = inv.DiscountAmount.ToString(CultureInfo.InvariantCulture)
        };
    }

    public override async Task<MembershipFeeInvoiceDetailResponse> GetMembershipFeeInvoiceBySource(GetMembershipFeeInvoiceBySourceRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.TenantId, out var tenantId) || tenantId == Guid.Empty || !Guid.TryParse(request.SourceId, out var sourceId) || sourceId == Guid.Empty)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "INVALID_QUERY"));
        }

        var detail = await mediator.Send(new CQRS.MembershipFeeInvoices.Queries.BySource.BySourceQuery(sourceId, tenantId), context.CancellationToken);
        var inv = detail.Invoice;
        var response = new MembershipFeeInvoiceDetailResponse
        {
            Invoice = new MembershipFeeInvoiceResponse
            {
                Created = false,
                InvoiceId = inv.InvoiceId.ToString("D"),
                InvoiceNumber = inv.InvoiceNumber,
                TenantId = inv.TenantId.ToString("D"),
                SourceType = inv.SourceType.ToString(),
                SourceId = inv.SourceId.ToString("D"),
                PayerType = inv.PayerType.ToString(),
                PayerId = inv.PayerId.ToString("D"),
                PayeeType = inv.PayeeType.ToString(),
                PayeeId = inv.PayeeId?.ToString("D") ?? string.Empty,
                DueAt = inv.DueAt?.ToString("O") ?? string.Empty,
                Status = inv.Status.ToString(),
                TotalAmount = inv.TotalAmount.ToString(CultureInfo.InvariantCulture),
                DiscountAmount = inv.DiscountAmount.ToString(CultureInfo.InvariantCulture)
            }
        };
        // Keep the gRPC contract: one item represents the invoice's single price snapshot.
        response.Lines.Add(new MembershipFeeInvoiceLineItem { LineId = inv.InvoiceId.ToString("D"), Description = inv.Description, Quantity = "1", UnitPrice = inv.Subtotal.ToString(CultureInfo.InvariantCulture), LineTotal = inv.Subtotal.ToString(CultureInfo.InvariantCulture) });

        return response;
    }
}
