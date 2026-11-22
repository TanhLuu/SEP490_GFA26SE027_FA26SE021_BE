using BizConnect.BillingPayment.Application.Features.FinanceWorkspace;
using BizConnect.BillingPayment.Application.Common;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinanceWorkspace.Queries.FinanceWorkspaceDetail;
public sealed class FinanceWorkspaceDetailQueryHandler(IBillingActor actor, IFinanceWorkspaceStore store) : IRequestHandler<FinanceWorkspaceDetailQuery, FinanceInvoiceDetail>
{
    public async Task<FinanceInvoiceDetail> Handle(FinanceWorkspaceDetailQuery command, CancellationToken ct)
    {
        var identity = actor.Identity;
        BillingActor.Require(identity is not null, 401, "UNAUTHENTICATED");
        BillingActor.Require(identity is { RoleKind: "SYSTEM", RoleCode: "SUPER_ADMIN", ScopeType: "PLATFORM" }, 403, "PLATFORM_FINANCE_FORBIDDEN");
        BillingActor.Require(command.Id != Guid.Empty, 400, "INVALID_INVOICE_ID");
        // Attempts, transactions and receipts load through the shared invoice endpoints, as on the Association Admin page.
        var detail = await store.DetailAsync(command.Id, ct);
        // A business invoice to an association is not part of the platform workspace.
        BillingActor.Require(detail is not null && detail.Invoice.Invoice.PayeeType == BizConnect.BillingPayment.Domain.Enums.PayeeType.PLATFORM, 404, "INVOICE_NOT_FOUND");
        return detail!;
    }
}
