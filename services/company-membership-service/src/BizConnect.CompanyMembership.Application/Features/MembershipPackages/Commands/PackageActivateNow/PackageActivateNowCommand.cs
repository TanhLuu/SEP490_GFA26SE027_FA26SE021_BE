using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageActivateNow;
public sealed record PackageActivateNowCommand(Guid company, Guid memberId, Guid subscriptionId, ApplyMembershipPackageInput input) : IRequest<PackageSubscriptionView>;
