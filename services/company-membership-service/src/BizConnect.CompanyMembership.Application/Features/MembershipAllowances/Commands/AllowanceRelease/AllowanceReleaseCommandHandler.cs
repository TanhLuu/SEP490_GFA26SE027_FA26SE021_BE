using System.Security.Cryptography;
using System.Text;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceRelease;
public sealed class AllowanceReleaseCommandHandler(MembershipAllowanceActions membershipAllowanceActions) : IRequestHandler<AllowanceReleaseCommand, AllowanceDecision>
{
    public Task<AllowanceDecision> Handle(AllowanceReleaseCommand request, CancellationToken ct) => membershipAllowanceActions.AllowanceReleaseAsync(request.input, ct);
}
