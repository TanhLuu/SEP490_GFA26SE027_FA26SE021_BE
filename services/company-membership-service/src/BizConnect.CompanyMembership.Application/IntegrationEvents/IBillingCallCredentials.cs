using System.Text.Json;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.IntegrationEvents;
public interface IBillingCallCredentials
{
    Task<BillingCallCredential> GetAsync(BillingCredentialPurpose purpose, Guid tenantId, CancellationToken ct);
}
