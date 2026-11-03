using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistrationHistory;
public sealed class GetRegistrationHistoryQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, ICompanyQueryStore queries, IRegistrationStore registrationStore, MediatR.ISender mediator) : RegistrationContext(store, actor, clock, storage, queries, registrationStore, mediator), IRequestHandler<GetRegistrationHistoryQuery, IReadOnlyList<BusinessRegistrationHistory>>
{
    public async Task<IReadOnlyList<BusinessRegistrationHistory>> Handle(GetRegistrationHistoryQuery request, CancellationToken cancellationToken)
    {
        var id = request.RegistrationId;
        var admin = request.Admin;
        var ct = cancellationToken;
        await LoadAsync(id, admin, ct);
        return (await store.ListAsync<BusinessRegistrationHistory>(x => x.RegistrationId == id, ct)).OrderBy(x => x.ChangedAt).ThenBy(x => x.HistoryId).ToArray();
    }
}
