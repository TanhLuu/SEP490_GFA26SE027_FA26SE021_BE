using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageCancel;
public sealed record PackageCancelCommand(Guid company, Guid memberId, Guid subscriptionId) : IRequest<PackageSubscriptionView>;
