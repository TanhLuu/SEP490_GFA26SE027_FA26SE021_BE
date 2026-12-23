using System.Text.Json;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.IntegrationEvents;
public interface IBillingMembershipFeeClient
{
    Task<BillingInvoiceReference> CreateAsync(MembershipFeeInvoiceRequestV1 request, CancellationToken ct);
    Task<BillingInvoiceReference?> FindBySourceAsync(Guid tenantId, Guid obligationId, CancellationToken ct);
    /// <summary>Whether the association has an approved payout account in use, so package fees can be paid.</summary>
    Task<bool> CanReceiveAsync(Guid tenantId, CancellationToken ct);
    Task CancelAsync(Guid tenantId, Guid obligationId, Guid companyId, string reason, CancellationToken ct) => throw new BusinessException(503, "BILLING_CANCELLATION_UNAVAILABLE");
}
