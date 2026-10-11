using BizConnect.PlatformTenant.Application.Abstractions;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.PagedLists.Queries.AssociationColors;

public sealed class AssociationColorsQueryHandler(IPlatformListQueries service)
    : IRequestHandler<AssociationColorsQuery, AssociationColorsResponse>
{
    public Task<AssociationColorsResponse> Handle(AssociationColorsQuery request, CancellationToken ct) =>
        service.GetAssociationColorsAsync(request.TenantId, ct);
}
