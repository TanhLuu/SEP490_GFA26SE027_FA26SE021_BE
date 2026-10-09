using System.Globalization;
using BizConnect.BillingPayment.API.Security;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.Contracts.Billing.V1;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using CQRS = BizConnect.BillingPayment.Application.Features;

namespace BizConnect.BillingPayment.API.GrpcServices;

[Authorize(AuthenticationSchemes = BillingServiceAuthentication.SchemeName)]
public sealed class GrpcMembershipFeeService(IMediator mediator) : BillingMembershipFeeService.BillingMembershipFeeServiceBase
{
    public override async Task<MembershipFeePolicyResponse> GetMembershipFeePolicy(GetMembershipFeePolicyRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.TenantId, out var tenantId) || tenantId == Guid.Empty ||
            !Guid.TryParse(request.MembershipTierId, out var tierId) || tierId == Guid.Empty)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "INVALID_MEMBERSHIP_FEE_POLICY_QUERY"));
        }

        var policy = await mediator.Send(new CQRS.MembershipFeePolicy.Queries.Resolve.ResolveQuery(tenantId, tierId), context.CancellationToken);

        return new MembershipFeePolicyResponse
        {
            FeeRequired = policy.FeeRequired,
            ChargeRuleId = policy.ChargeRuleId?.ToString("D") ?? string.Empty,
            EvaluatedAt = policy.EvaluatedAt.ToString("O")
        };
    }

    public override async Task<MembershipFeeInvoiceResponse> CreateMembershipFeeInvoice(CreateMembershipFeeInvoiceRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.TenantId, out var tenantId) || tenantId == Guid.Empty ||
            !Guid.TryParse(request.ObligationId, out var obligationId) || obligationId == Guid.Empty ||
            !Guid.TryParse(request.CompanyId, out var companyId) || companyId == Guid.Empty ||
            !Guid.TryParse(request.TierId, out var tierId) || tierId == Guid.Empty ||
            !DateTimeOffset.TryParse(request.DueAt, out var dueAt))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "INVALID_MEMBERSHIP_FEE_REQUEST"));
        }

        var req = new MembershipFeeInvoiceRequestV1
        {
            TenantId = tenantId,
            MembershipFeeObligationId = obligationId,
            CompanyId = companyId,
            MembershipTierId = tierId,
            DueAt = dueAt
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
            Currency = inv.Currency,
            TotalAmount = inv.TotalAmount.ToString(CultureInfo.InvariantCulture)
        };
    }

    public override async Task<MembershipFeeInvoiceDetailResponse> GetMembershipFeeInvoiceBySource(GetMembershipFeeInvoiceBySourceRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.TenantId, out var tenantId) || tenantId == Guid.Empty ||
            !Guid.TryParse(request.SourceId, out var sourceId) || sourceId == Guid.Empty)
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
                Currency = inv.Currency,
                TotalAmount = inv.TotalAmount.ToString(CultureInfo.InvariantCulture)
            }
        };

        foreach (var line in detail.Lines)
        {
            response.Lines.Add(new MembershipFeeInvoiceLineItem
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
}
