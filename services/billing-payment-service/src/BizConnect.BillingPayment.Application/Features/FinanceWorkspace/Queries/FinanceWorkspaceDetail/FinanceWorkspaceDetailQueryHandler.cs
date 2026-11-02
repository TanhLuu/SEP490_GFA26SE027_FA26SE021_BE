using BizConnect.BillingPayment.Application.Features.FinanceWorkspace;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;
using static BizConnect.BillingPayment.Application.Features.FinanceWorkspace.FinanceWorkspaceRules;

namespace BizConnect.BillingPayment.Application.Features.FinanceWorkspace.Queries.FinanceWorkspaceDetail;
public sealed class FinanceWorkspaceDetailQueryHandler(IBillingActor actor, IFinanceWorkspaceStore store) : IRequestHandler<FinanceWorkspaceDetailQuery, FinanceInvoiceDetail>
{
    public async Task<FinanceInvoiceDetail> Handle(FinanceWorkspaceDetailQuery command, CancellationToken ct)
    {
        var id = command.id;
        var attemptPage = command.attemptPage;
        var transactionPage = command.transactionPage;
        var pageSize = command.pageSize;
        Authorize();
        Page(attemptPage, pageSize);
        Page(transactionPage, pageSize);
        BillingActor.Require(id != Guid.Empty, 400, "INVALID_INVOICE_ID");
        return await store.DetailAsync(id, attemptPage, transactionPage, pageSize, FinanceWorkspaceRules.Projection, ct) ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
    }

    private void Authorize()
    {
        var identity = actor.Identity;
        BillingActor.Require(identity is not null, 401, "UNAUTHENTICATED");
        BillingActor.Require(identity is { RoleKind: "SYSTEM", RoleCode: "SUPER_ADMIN", ScopeType: "PLATFORM" }, 403, "PLATFORM_FINANCE_FORBIDDEN");
    }
}
