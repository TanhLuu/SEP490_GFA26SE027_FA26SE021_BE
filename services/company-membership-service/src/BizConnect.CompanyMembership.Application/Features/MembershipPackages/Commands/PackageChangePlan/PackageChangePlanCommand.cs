using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageChangePlan;
public sealed record PackageChangePlanCommand(Guid company, Guid memberId, ChangeMembershipPackageInput input) : IRequest<PackagePurchaseResult>;
