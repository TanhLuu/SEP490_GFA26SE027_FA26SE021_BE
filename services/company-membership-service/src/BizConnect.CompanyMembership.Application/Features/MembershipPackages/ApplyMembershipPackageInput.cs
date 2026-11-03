using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages;
public sealed record ApplyMembershipPackageInput(bool AcceptRemainingTimeLoss = false);
