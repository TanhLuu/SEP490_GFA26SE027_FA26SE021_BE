using System.Text.Json;
using MediatR;

namespace BizConnect.CompanyMembership.Application.IntegrationEvents;
public interface IBillingCallCredentials
{
    Task<BillingCallCredential> GetAsync(BillingCredentialPurpose purpose, Guid tenantId, CancellationToken ct);
}
