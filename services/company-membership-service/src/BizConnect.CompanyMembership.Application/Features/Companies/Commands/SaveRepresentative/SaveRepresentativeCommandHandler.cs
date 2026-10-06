using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.SaveRepresentative;

public sealed class SaveRepresentativeCommandHandler(CompanyProfileService profiles) : IRequestHandler<SaveRepresentativeCommand, CompanyRepresentative>
{
    public Task<CompanyRepresentative> Handle(SaveRepresentativeCommand request, CancellationToken cancellationToken)
        => profiles.RepresentativeAsync(request.CompanyId, request.RepresentativeId, request.Input, cancellationToken);
}
