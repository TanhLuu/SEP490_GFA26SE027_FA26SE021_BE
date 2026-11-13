using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Features.Documents;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyLogo;
/// <summary>The logo image of an active company; null when it has none.</summary>
public sealed record GetCompanyLogoQuery(Guid CompanyId) : IQuery<DocumentDownload?>;

public sealed class GetCompanyLogoQueryHandler(CompanyLogo logo) : IRequestHandler<GetCompanyLogoQuery, DocumentDownload?>
{
    public Task<DocumentDownload?> Handle(GetCompanyLogoQuery request, CancellationToken cancellationToken) =>
        logo.ReadAsync(request.CompanyId, cancellationToken);
}
