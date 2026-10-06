using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.RespondInformationRequest;

public sealed class RespondInformationRequestCommandHandler(MembershipApplicationService applications) : IRequestHandler<RespondInformationRequestCommand, MembershipInformationRequest>
{
    public Task<MembershipInformationRequest> Handle(RespondInformationRequestCommand request, CancellationToken cancellationToken)
        => applications.RespondRequestAsync(request.ApplicationId, request.RequestId, request.Input, cancellationToken);
}
