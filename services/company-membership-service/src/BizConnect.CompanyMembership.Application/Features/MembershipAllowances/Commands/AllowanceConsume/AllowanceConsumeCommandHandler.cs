using System.Security.Cryptography;
using System.Text;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceConsume;
public sealed class AllowanceConsumeCommandHandler(MembershipAllowanceActions membershipAllowanceActions) : IRequestHandler<AllowanceConsumeCommand, AllowanceDecision>
{
    public Task<AllowanceDecision> Handle(AllowanceConsumeCommand request, CancellationToken ct) => membershipAllowanceActions.AllowanceConsumeAsync(request.input, ct);
}
