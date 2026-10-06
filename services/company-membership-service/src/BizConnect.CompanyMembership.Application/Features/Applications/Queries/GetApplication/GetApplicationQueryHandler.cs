using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.GetApplication;

public sealed class GetApplicationQueryHandler(MembershipApplicationService applications) : IRequestHandler<GetApplicationQuery, MembershipApplicationView>
{
    public Task<MembershipApplicationView> Handle(GetApplicationQuery request, CancellationToken cancellationToken)
        => applications.GetAsync(request.ApplicationId, cancellationToken);
}
