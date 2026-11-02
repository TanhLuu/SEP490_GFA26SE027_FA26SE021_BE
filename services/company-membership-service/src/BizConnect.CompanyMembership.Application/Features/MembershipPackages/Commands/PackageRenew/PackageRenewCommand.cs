using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageRenew;
public sealed record PackageRenewCommand(Guid company, Guid memberId, RenewMembershipPackageInput input) : IRequest<PackagePurchaseResult>;
