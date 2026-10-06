using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Commands.AddRegistrationDocument;

public sealed class AddRegistrationDocumentCommandHandler(RegistrationService registrations) : IRequestHandler<AddRegistrationDocumentCommand, BusinessRegistrationDocument>
{
    public Task<BusinessRegistrationDocument> Handle(AddRegistrationDocumentCommand request, CancellationToken cancellationToken)
        => registrations.AddDocumentAsync(request.RegistrationId, request.Input, cancellationToken);
}
