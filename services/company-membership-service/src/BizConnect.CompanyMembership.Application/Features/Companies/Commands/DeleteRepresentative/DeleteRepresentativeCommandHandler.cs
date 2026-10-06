using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.DeleteRepresentative;

public sealed class DeleteRepresentativeCommandHandler(CompanyProfileService profiles) : IRequestHandler<DeleteRepresentativeCommand, bool>
{
    public Task<bool> Handle(DeleteRepresentativeCommand request, CancellationToken cancellationToken)
        => profiles.DeleteRepresentativeAsync(request.CompanyId, request.RepresentativeId, request.Input, cancellationToken);
}
