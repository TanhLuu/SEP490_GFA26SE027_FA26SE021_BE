using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageAssociationCancel;
public sealed record PackageAssociationCancelCommand(Guid tenant, Guid memberId, Guid subscriptionId) : IRequest<PackageSubscriptionView>;
