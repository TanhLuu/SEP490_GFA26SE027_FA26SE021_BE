using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Registrations;
namespace BizConnect.CompanyMembership.Application.Features.Registrations.Queries.ListMyRegistrations;
public sealed class ListMyRegistrationsQueryHandler(IBusinessActor actor, IRegistrationStore registrationStore) : IRequestHandler<ListMyRegistrationsQuery, MyRegistrationPage>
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
