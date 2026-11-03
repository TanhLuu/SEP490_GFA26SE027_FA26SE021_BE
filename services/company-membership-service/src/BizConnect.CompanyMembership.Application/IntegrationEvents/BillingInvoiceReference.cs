using System.Text.Json;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.IntegrationEvents;
public sealed record BillingInvoiceReference(Guid InvoiceId, Guid TenantId, string SourceType, Guid SourceId, string PayerType, Guid PayerId, string PayeeType, Guid? PayeeId, DateTimeOffset? DueAt, string? Status = null);
