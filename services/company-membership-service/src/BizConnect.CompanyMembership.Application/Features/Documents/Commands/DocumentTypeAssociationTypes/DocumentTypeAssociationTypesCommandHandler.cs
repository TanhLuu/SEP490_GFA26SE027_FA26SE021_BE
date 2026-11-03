using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Documents;
namespace BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeAssociationTypes;
public sealed class DocumentTypeAssociationTypesCommandHandler(ICompanyDataStore store) : IRequestHandler<DocumentTypeAssociationTypesCommand, IReadOnlyList<AssociationDocumentType>>
{
    public async Task<IReadOnlyList<AssociationDocumentType>> Handle(DocumentTypeAssociationTypesCommand request, CancellationToken ct)
    {
        return (await store.ListAsync<RegistrationDocumentType>(x => x.Status == ActiveStatus.ACTIVE && x.ForAssociation, ct)).OrderByDescending(x => x.RequiredForAssociation).ThenBy(x => x.Name).ThenBy(x => x.Code).Select(x => new AssociationDocumentType(x.Code, x.Name, x.Description, x.RequiredForAssociation)).ToArray();
    }
}
