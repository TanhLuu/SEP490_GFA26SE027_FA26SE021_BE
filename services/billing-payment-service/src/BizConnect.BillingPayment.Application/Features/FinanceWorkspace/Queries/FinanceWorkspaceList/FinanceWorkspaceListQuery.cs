using BizConnect.BillingPayment.Application.Features.FinanceWorkspace;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;
using static BizConnect.BillingPayment.Application.Features.FinanceWorkspace.FinanceWorkspaceRules;

namespace BizConnect.BillingPayment.Application.Features.FinanceWorkspace.Queries.FinanceWorkspaceList;
public sealed record FinanceWorkspaceListQuery(FinanceInvoiceQuery query) : IRequest<FinanceInvoicePage>;
