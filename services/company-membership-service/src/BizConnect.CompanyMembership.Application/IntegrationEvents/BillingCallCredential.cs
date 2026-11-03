using System.Text.Json;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.IntegrationEvents;
public sealed record BillingCallCredential(string Scheme, string Value)
{
    public override string ToString() => "BillingCallCredential [REDACTED]";
}
