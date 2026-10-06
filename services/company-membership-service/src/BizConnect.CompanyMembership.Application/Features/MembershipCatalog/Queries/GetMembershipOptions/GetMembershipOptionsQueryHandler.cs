using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetMembershipOptions;

public sealed class GetMembershipOptionsQueryHandler(MembershipCatalogService catalog) : IRequestHandler<GetMembershipOptionsQuery, MembershipOptions>
{
    public Task<MembershipOptions> Handle(GetMembershipOptionsQuery request, CancellationToken cancellationToken)
        => catalog.OptionsAsync(request.CompanyId, request.TenantId, cancellationToken);
}
