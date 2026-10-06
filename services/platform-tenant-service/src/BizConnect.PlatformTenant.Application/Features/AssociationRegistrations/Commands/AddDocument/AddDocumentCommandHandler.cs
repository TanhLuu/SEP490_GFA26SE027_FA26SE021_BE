using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations.Commands.AddDocument;

public sealed class AddDocumentCommandHandler(IAssociationRegistrationService service)
    : IRequestHandler<AddDocumentCommand, AssociationRegistrationDocumentResponse>
{
    public Task<AssociationRegistrationDocumentResponse> Handle(AddDocumentCommand request, CancellationToken cancellationToken) =>
        service.AddDocumentAsync(request.RegistrationId, request.Request, cancellationToken);
}
