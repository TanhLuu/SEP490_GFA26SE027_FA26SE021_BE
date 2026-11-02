using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantAvailability.Queries.GetPaymentActivity;
public sealed record GetPaymentActivityQuery(Guid TenantId) : IRequest<TenantPaymentActivityView?>;
