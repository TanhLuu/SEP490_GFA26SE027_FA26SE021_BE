using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using MediatR;
using static BizConnect.BillingPayment.Application.Features.Invoices.InvoiceUseCaseRules;

namespace BizConnect.BillingPayment.Application.Features.Invoices.Queries.LoadInvoiceDetail;
public sealed record InvoiceDetailQuery(Invoice invoice) : IRequest<InvoiceDetail>;
