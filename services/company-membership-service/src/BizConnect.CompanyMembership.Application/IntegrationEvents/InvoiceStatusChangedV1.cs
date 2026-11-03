using System.Text.Json;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.IntegrationEvents;
public sealed record InvoiceStatusChangedV1(Guid InvoiceId, string SourceType, Guid SourceId, Guid TenantId, string PayerType, Guid PayerId, string PayeeType, Guid? PayeeId, string FromStatus, string ToStatus, DateTimeOffset OccurredAt);
