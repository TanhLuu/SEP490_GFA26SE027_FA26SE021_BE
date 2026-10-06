using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations.Commands.DeleteDocument;

public sealed class DeleteDocumentCommandHandler(IAssociationRegistrationService service)
    : IRequestHandler<DeleteDocumentCommand, Unit>
{
    public async Task<Unit> Handle(DeleteDocumentCommand request, CancellationToken cancellationToken)
    {
        await service.DeleteDocumentAsync(request.RegistrationId, request.DocumentId, cancellationToken);
        return Unit.Value;
    }
}
