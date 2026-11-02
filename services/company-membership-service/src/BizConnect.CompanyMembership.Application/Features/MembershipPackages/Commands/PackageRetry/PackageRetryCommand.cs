using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageRetry;
public sealed record PackageRetryCommand(Guid company, Guid memberId, Guid subscriptionId) : IRequest<PackagePurchaseResult>;
