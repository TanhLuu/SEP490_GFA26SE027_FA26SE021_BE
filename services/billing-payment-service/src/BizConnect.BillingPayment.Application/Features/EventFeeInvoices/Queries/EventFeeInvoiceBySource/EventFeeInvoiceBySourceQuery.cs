using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using MediatR;
using BizConnect.BillingPayment.Application.Features.EventFeeInvoices;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using static BizConnect.BillingPayment.Application.Features.EventFeeInvoices.EventFeeInvoiceRules;

namespace BizConnect.BillingPayment.Application.Features.EventFeeInvoices.Queries.EventFeeInvoiceBySource;
public sealed record EventFeeInvoiceBySourceQuery(Guid Registration, Guid Tenant) : IQuery<InvoiceResultV1>;
