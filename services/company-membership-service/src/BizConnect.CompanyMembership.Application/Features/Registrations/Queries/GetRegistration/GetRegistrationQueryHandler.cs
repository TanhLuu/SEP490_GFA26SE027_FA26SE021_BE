using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistration;
public sealed class GetRegistrationQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, ICompanyQueryStore queries, IRegistrationStore registrationStore, MediatR.ISender mediator) : RegistrationContext(store, actor, clock, storage, queries, registrationStore, mediator), IRequestHandler<GetRegistrationQuery, RegistrationView>
{
    public async Task<RegistrationView> Handle(GetRegistrationQuery request, CancellationToken cancellationToken)
    {
        var id = request.RegistrationId;
        var admin = request.Admin;
        var ct = cancellationToken;
        var registration = await LoadAsync(id, admin, ct);
        return await ViewAsync(registration, await CompanyAsync(registration, ct), ct);
    }
}
