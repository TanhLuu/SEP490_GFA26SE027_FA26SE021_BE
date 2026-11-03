using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageActivateNow;
public sealed record PackageActivateNowCommand(Guid company, Guid memberId, Guid subscriptionId, ApplyMembershipPackageInput input) : IRequest<PackageSubscriptionView>;
