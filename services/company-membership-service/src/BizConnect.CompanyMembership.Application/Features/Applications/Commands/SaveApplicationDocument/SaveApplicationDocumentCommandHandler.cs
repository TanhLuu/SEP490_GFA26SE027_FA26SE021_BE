using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.SaveApplicationDocument;

public sealed class SaveApplicationDocumentCommandHandler(MembershipApplicationService applications) : IRequestHandler<SaveApplicationDocumentCommand, MembershipApplicationDocument>
{
    public Task<MembershipApplicationDocument> Handle(SaveApplicationDocumentCommand request, CancellationToken cancellationToken)
        => applications.WriteDocumentAsync(request.ApplicationId, request.DocumentId, request.Input, cancellationToken);
}
