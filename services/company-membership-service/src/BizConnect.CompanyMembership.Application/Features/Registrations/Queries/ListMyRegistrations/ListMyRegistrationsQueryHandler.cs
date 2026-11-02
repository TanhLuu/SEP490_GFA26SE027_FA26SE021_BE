using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Queries.ListMyRegistrations;
public sealed class ListMyRegistrationsQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, ICompanyQueryStore queries, IRegistrationStore registrationStore, MediatR.ISender mediator) : RegistrationContext(store, actor, clock, storage, queries, registrationStore, mediator), IRequestHandler<ListMyRegistrationsQuery, MyRegistrationPage>
{
    public async Task<MyRegistrationPage> Handle(ListMyRegistrationsQuery request, CancellationToken cancellationToken)
    {
        var status = request.Status;
        var page = request.PageNumber;
        var pageSize = request.PageSize;
        var ct = cancellationToken;
        await actor.ApplicantAsync(ct);
        Rules.Page(page, pageSize);
        Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
        return await registrationStore.MyRegistrationsAsync(actor.AccountId, status, page, pageSize, ct);
    }
}
