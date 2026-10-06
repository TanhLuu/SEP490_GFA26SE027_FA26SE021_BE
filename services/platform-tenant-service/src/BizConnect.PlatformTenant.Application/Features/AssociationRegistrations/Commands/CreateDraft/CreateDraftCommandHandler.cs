using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations.Commands.CreateDraft;

public sealed class CreateDraftCommandHandler(IAssociationRegistrationService service)
    : IRequestHandler<CreateDraftCommand, AssociationRegistrationResponse>
{
    public Task<AssociationRegistrationResponse> Handle(CreateDraftCommand request, CancellationToken cancellationToken) =>
        service.CreateDraftAsync(request.Request, cancellationToken);
}
