using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.B2B;
namespace BizConnect.CompanyMembership.Application.Features.B2B.Queries.GetB2BCompanySnapshot;
public sealed class GetB2BCompanySnapshotQueryHandler(IB2BSnapshotStore store) : IRequestHandler<GetB2BCompanySnapshotQuery, B2BCompanySnapshot>
{
    public async Task<B2BCompanySnapshot> Handle(GetB2BCompanySnapshotQuery r, CancellationToken ct)
    {
        var rows = await store.ReadAsync(r.CompanyId, null, null, B2BSnapshotRules.Project, ct);
        return rows.SingleOrDefault() ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
    }
}
