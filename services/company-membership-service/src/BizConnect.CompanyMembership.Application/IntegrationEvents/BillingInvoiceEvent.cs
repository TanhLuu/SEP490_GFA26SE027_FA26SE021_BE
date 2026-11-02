using System.Text.Json;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.IntegrationEvents;
// Internal trusted-consumer handoff, NOT an HTTP input or evidence of trust by itself.
// The eventual broker adapter must verify Billing origin before calling HandleVerifiedBillingAsync.
public sealed record BillingInvoiceEvent(Guid EventId, string EventType, int PayloadVersion, string Payload, DateTimeOffset OccurredAt);
