using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageReconcile;
public sealed record PackageReconcileCommand(Guid company, Guid memberId, Guid subscriptionId) : IRequest<PackageSubscriptionView>;
