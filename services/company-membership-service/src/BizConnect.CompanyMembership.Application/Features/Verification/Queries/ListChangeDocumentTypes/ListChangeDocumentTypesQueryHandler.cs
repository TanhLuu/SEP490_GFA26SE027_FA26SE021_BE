using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Documents;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListChangeDocumentTypes;
public sealed class ListChangeDocumentTypesQueryHandler(ICompanyDataStore store, IBusinessActor actor) : IRequestHandler<ListChangeDocumentTypesQuery, IReadOnlyList<DocumentTypeRequirement>>
{
    public async Task<IReadOnlyList<DocumentTypeRequirement>> Handle(ListChangeDocumentTypesQuery request, CancellationToken ct)
    {
        var companyId = request.CompanyId;
        await actor.OwnerAsync(companyId, ct);
        return (await store.ListAsync<RegistrationDocumentType>(x => x.Status == ActiveStatus.ACTIVE && x.ForBusiness, ct)).OrderBy(x => x.Name).Select(x => new DocumentTypeRequirement(x.Code, x.Name)).ToArray();
    }
}
