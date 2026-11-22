using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdateCompanyLogo;
/// <summary>Replaces the owner's company logo, or removes it when Content is null.</summary>
public sealed record UpdateCompanyLogoCommand(Guid CompanyId, string? ContentType, Stream? Content) : ICommand<CompanyView>;

public sealed class UpdateCompanyLogoCommandHandler(CompanyLogo logo) : IRequestHandler<UpdateCompanyLogoCommand, CompanyView>
{
    public Task<CompanyView> Handle(UpdateCompanyLogoCommand request, CancellationToken cancellationToken) =>
        request.Content is null
            ? logo.RemoveAsync(request.CompanyId, cancellationToken)
            : logo.ReplaceAsync(request.CompanyId, request.ContentType ?? "", request.Content, cancellationToken);
}
