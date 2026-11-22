using MediatR;

using BizConnect.CompanyMembership.Application.Features.Applications;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.GetApplication;
public sealed class GetApplicationQueryHandler(MembershipApplicationActions actions) : IRequestHandler<GetApplicationQuery, MembershipApplicationView>
{
    public async Task<MembershipApplicationView> Handle(GetApplicationQuery request, CancellationToken cancellationToken)
    {
        var id = request.ApplicationId;
        var ct = cancellationToken;
        return await actions.ViewAsync(await actions.OwnerApplicationAsync(id, ct), ct);
    }
}
