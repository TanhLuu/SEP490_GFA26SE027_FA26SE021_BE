using System.Security.Cryptography;
using System.Text;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceFields;
public sealed class AllowanceFieldsQueryHandler(IBusinessActor actor) : IRequestHandler<AllowanceFieldsQuery, IReadOnlyList<AllowanceField>>
{
    public async Task<IReadOnlyList<AllowanceField>> Handle(AllowanceFieldsQuery request, CancellationToken ct)
    {
        await actor.ApplicantAsync(ct);
        return MembershipAllowanceFields.All;
    }
}
