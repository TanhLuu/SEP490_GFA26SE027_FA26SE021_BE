using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.B2B;
namespace BizConnect.CompanyMembership.Application.Features.B2B.Queries.GetB2BCompanyPage;
public sealed class GetB2BCompanyPageQueryHandler(IB2BSnapshotStore store) : IRequestHandler<GetB2BCompanyPageQuery, IReadOnlyList<B2BCompanySnapshot>>
{
    public async Task<IReadOnlyList<B2BCompanySnapshot>> Handle(GetB2BCompanyPageQuery r, CancellationToken ct)
    {
        if (r.Size is < 1 or > 100 || r.After == Guid.Empty || r.TenantId == Guid.Empty)
            throw new BusinessException(400, "INVALID_PAGINATION");
        return await store.ReadAsync(null, r.After, r.Size, B2BSnapshotRules.Project, ct, r.TenantId);
    }
}
