using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageChangePlan;
public sealed record PackageChangePlanCommand(Guid company, Guid memberId, ChangeMembershipPackageInput input) : IRequest<PackagePurchaseResult>;
