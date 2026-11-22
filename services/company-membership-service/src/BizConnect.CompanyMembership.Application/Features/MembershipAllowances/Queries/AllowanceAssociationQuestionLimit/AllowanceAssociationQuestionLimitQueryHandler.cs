using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
using System.Security.Cryptography;
using System.Text;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceAssociationQuestionLimit;
public sealed class AllowanceAssociationQuestionLimitQueryHandler(MembershipAllowanceActions membershipAllowanceActions, IBusinessActor actor) : IRequestHandler<AllowanceAssociationQuestionLimitQuery, long>
{
    public async Task<long> Handle(AllowanceAssociationQuestionLimitQuery request, CancellationToken ct)
    {
        var tenant = request.tenant;
        await actor.AssociationAsync(tenant, ct);
        return await membershipAllowanceActions.AllowanceQuestionLimitAsync(tenant, ct);
    }
}
