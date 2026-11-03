using MediatR;

using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetAssociationColors;
public sealed class GetAssociationColorsQueryHandler(IPlatformListStore service) : IRequestHandler<GetAssociationColorsQuery, AssociationColorsResponse>
{
    public async Task<AssociationColorsResponse> Handle(GetAssociationColorsQuery request, CancellationToken ct) => await service.GetAssociationColorsAsync(request.TenantId, ct) ?? throw new NotFoundException("Active association was not found.");
}
