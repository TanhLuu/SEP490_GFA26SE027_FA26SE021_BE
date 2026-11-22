using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageRetry;
public sealed record PackageRetryCommand(Guid company, Guid memberId, Guid subscriptionId) : IRequest<PackagePurchaseResult>;
