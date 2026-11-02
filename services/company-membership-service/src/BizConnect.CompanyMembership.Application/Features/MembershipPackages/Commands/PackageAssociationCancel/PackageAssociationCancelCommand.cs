using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageAssociationCancel;
public sealed record PackageAssociationCancelCommand(Guid tenant, Guid memberId, Guid subscriptionId) : IRequest<PackageSubscriptionView>;
