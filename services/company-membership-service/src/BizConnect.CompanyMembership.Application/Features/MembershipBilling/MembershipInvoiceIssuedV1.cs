using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipBilling;
public sealed record MembershipInvoiceIssuedV1(Guid InvoiceId, string InvoiceNumber, Guid MembershipFeeObligationId, Guid TenantId, Guid CompanyId, decimal TotalAmount, string Status, DateTimeOffset IssuedAt, DateTimeOffset? DueAt);
