using System.Text.Json;
using MediatR;

namespace BizConnect.CompanyMembership.Application.IntegrationEvents;
public sealed record BillingEventResult(bool Processed, bool Duplicate, string? ErrorCode);
