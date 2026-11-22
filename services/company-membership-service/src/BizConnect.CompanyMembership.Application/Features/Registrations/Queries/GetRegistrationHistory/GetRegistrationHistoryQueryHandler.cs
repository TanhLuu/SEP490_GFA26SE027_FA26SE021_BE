using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Registrations;
namespace BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistrationHistory;
public sealed class GetRegistrationHistoryQueryHandler(RegistrationActions actions, ICompanyDataStore store) : IRequestHandler<GetRegistrationHistoryQuery, IReadOnlyList<BusinessRegistrationHistoryView>>
{
    public async Task<IReadOnlyList<BusinessRegistrationHistoryView>> Handle(GetRegistrationHistoryQuery request, CancellationToken cancellationToken)
    {
        var r = await HandleCoreAsync(request, cancellationToken);
        return r.Select(BusinessRegistrationHistoryView.From).ToArray();
    }

    private async Task<IReadOnlyList<BusinessRegistrationHistory>> HandleCoreAsync(GetRegistrationHistoryQuery request, CancellationToken cancellationToken)
    {
        var id = request.RegistrationId;
        var admin = request.Admin;
        var ct = cancellationToken;
        await actions.LoadAsync(id, admin, ct);
        return (await store.ListAsync<BusinessRegistrationHistory>(x => x.RegistrationId == id, ct)).OrderBy(x => x.ChangedAt).ThenBy(x => x.HistoryId).ToArray();
    }
}
