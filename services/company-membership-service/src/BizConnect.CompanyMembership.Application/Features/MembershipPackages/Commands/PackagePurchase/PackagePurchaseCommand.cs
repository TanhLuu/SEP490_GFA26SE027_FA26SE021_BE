using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackagePurchase;
public sealed record PackagePurchaseCommand(Guid company, Guid memberId, PackagePurchaseInput input) : IRequest<PackagePurchaseResult>;
