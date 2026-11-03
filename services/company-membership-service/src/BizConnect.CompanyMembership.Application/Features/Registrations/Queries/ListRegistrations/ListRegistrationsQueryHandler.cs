using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Queries.ListRegistrations;
public sealed class ListRegistrationsQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, ICompanyQueryStore queries, IRegistrationStore registrationStore, MediatR.ISender mediator) : RegistrationContext(store, actor, clock, storage, queries, registrationStore, mediator), IRequestHandler<ListRegistrationsQuery, RegistrationPage>
{
    public async Task<RegistrationPage> Handle(ListRegistrationsQuery request, CancellationToken cancellationToken)
    {
        var status = request.Status;
        var search = request.Search;
        var page = request.PageNumber;
        var pageSize = request.PageSize;
        var ct = cancellationToken;
        await actor.SuperAdminAsync(ct);
        Rules.Page(page, pageSize);
        Rules.Require(search is null || search.Length <= 255, 400, "INVALID_SEARCH");
        Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
        return await registrationStore.RegistrationsAsync(status, search, page, pageSize, ct);
    }
}
