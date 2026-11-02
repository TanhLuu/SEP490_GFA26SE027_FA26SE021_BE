using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistrationDocuments;
public sealed class GetRegistrationDocumentsQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, ICompanyQueryStore queries, IRegistrationStore registrationStore, MediatR.ISender mediator) : RegistrationContext(store, actor, clock, storage, queries, registrationStore, mediator), IRequestHandler<GetRegistrationDocumentsQuery, IReadOnlyList<RegistrationDocumentView>>
{
    public async Task<IReadOnlyList<RegistrationDocumentView>> Handle(GetRegistrationDocumentsQuery request, CancellationToken cancellationToken)
    {
        var id = request.RegistrationId;
        var admin = request.Admin;
        var ct = cancellationToken;
        await LoadAsync(id, admin, ct);
        return await RegistrationDocumentViews.ReadAsync(store, id, ct);
    }
}
