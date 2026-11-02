using BizConnect.PlatformTenant.Application.Common;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.PagedLists.Queries.AssociationColors;
public sealed class AssociationColorsQueryHandler(IPlatformListStore service) : IRequestHandler<AssociationColorsQuery, AssociationColorsResponse>
{
    public async Task<AssociationColorsResponse> Handle(AssociationColorsQuery request, CancellationToken ct) => await service.GetAssociationColorsAsync(request.TenantId, ct) ?? throw new BizConnect.PlatformTenant.Application.Common.NotFoundException("Active association was not found.");
}
