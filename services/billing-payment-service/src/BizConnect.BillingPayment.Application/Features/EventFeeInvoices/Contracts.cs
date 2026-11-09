using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;

namespace BizConnect.BillingPayment.Application.Features.EventFeeInvoices;
/// <summary>Community asks for the fee invoice of one paid-event registration (the registration is the source).</summary>
public sealed record EventFeeInvoiceRequestV1(Guid TenantId, Guid EventId, Guid RegistrationId, Guid CompanyId, DateTimeOffset DueAt, decimal Amount, string? EventTitle = null);
