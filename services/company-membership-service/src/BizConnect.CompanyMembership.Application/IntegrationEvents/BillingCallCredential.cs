using System.Text.Json;
using MediatR;

namespace BizConnect.CompanyMembership.Application.IntegrationEvents;
public sealed record BillingCallCredential(string Scheme, string Value)
{
    public override string ToString() => "BillingCallCredential [REDACTED]";
}
