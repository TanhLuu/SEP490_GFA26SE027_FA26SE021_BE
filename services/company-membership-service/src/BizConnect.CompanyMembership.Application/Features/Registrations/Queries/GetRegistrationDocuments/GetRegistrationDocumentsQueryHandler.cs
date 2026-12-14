using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.Registrations;
namespace BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistrationDocuments;
public sealed class GetRegistrationDocumentsQueryHandler(RegistrationActions actions, ICompanyDataStore store) : IRequestHandler<GetRegistrationDocumentsQuery, IReadOnlyList<RegistrationDocumentView>>
{
    public async Task<IReadOnlyList<RegistrationDocumentView>> Handle(GetRegistrationDocumentsQuery request, CancellationToken cancellationToken)
    {
        var id = request.RegistrationId;
        var admin = request.Admin;
        var ct = cancellationToken;
        await actions.LoadAsync(id, admin, ct);
        return await RegistrationDocumentViews.ReadAsync(store, id, ct, includeHistory: admin);
    }
}
