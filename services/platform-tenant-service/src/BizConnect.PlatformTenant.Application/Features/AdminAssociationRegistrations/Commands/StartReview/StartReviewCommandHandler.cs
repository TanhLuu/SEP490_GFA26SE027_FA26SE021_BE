using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminAssociationRegistrations.Commands.StartReview;

public sealed class StartReviewCommandHandler(IAssociationRegistrationService service)
    : IRequestHandler<StartReviewCommand, AssociationRegistrationResponse>
{
    public Task<AssociationRegistrationResponse> Handle(StartReviewCommand request, CancellationToken cancellationToken) =>
        service.StartReviewAsync(request.RegistrationId, cancellationToken);
}
