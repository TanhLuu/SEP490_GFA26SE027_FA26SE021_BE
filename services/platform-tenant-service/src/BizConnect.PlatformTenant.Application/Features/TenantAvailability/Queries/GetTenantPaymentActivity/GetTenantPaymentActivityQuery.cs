using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantAvailability.Queries.GetTenantPaymentActivity;
public sealed record GetTenantPaymentActivityQuery(Guid TenantId) : IRequest<TenantPaymentActivityView?>;
