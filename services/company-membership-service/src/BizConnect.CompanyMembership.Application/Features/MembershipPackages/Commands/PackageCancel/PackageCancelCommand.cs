using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageCancel;
public sealed record PackageCancelCommand(Guid company, Guid memberId, Guid subscriptionId) : IRequest<PackageSubscriptionView>;
