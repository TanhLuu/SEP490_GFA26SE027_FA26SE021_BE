using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Application.Features.Registrations.Queries.ListRegistrations;
public sealed class ListRegistrationsQueryHandler(IBusinessActor actor, IRegistrationStore registrationStore, TimeProvider clock) : IRequestHandler<ListRegistrationsQuery, RegistrationPage>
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
        return await registrationStore.RegistrationsAsync(status, search, page, pageSize, ct, request.ReviewOverdue ? clock.GetUtcNow().AddDays(-CompanyVerificationRules.ReviewDays) : null);
    }
}
