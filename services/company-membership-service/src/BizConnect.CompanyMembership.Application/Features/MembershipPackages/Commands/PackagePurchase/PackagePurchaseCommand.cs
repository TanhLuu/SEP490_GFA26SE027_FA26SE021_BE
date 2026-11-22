using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackagePurchase;
public sealed record PackagePurchaseCommand(Guid company, Guid memberId, PackagePurchaseInput input) : IRequest<PackagePurchaseResult>;
