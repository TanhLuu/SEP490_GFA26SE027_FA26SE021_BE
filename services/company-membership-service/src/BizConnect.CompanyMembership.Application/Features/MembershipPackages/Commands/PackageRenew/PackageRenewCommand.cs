using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageRenew;
public sealed record PackageRenewCommand(Guid company, Guid memberId, RenewMembershipPackageInput input) : IRequest<PackagePurchaseResult>;
