using BizConnect.BillingPayment.Application.Features.FinanceWorkspace;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;
using static BizConnect.BillingPayment.Application.Features.FinanceWorkspace.FinanceWorkspaceRules;

namespace BizConnect.BillingPayment.Application.Features.FinanceWorkspace.Queries.FinanceWorkspaceDetail;
public sealed record FinanceWorkspaceDetailQuery(Guid id, int attemptPage, int transactionPage, int pageSize) : IRequest<FinanceInvoiceDetail>;
