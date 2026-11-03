using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantAvailability.Queries.GetPaymentActivity;
public sealed class GetPaymentActivityQueryHandler(ITenantAvailabilityStore store) : IRequestHandler<GetPaymentActivityQuery, TenantPaymentActivityView?>
{
    public async Task<TenantPaymentActivityView?> Handle(GetPaymentActivityQuery request, CancellationToken ct)
    {
        var tenant = await store.TenantAsync(request.TenantId, ct);
        if (tenant is null)
            return null;
        // A pending association pays its first plan only after the legal dossier is approved; any other value is "on hold".
        var status = tenant.Status == TenantStatus.PENDING && !await store.LegalApprovedAsync(request.TenantId, ct) ? "VERIFICATION_REQUIRED" : tenant.Status.ToString();
        return new(request.TenantId, status, tenant.Version);
    }
}
