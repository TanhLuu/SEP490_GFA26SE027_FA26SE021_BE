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
        return await store.DetailAsync(command.Id, ct) ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
    }
}
