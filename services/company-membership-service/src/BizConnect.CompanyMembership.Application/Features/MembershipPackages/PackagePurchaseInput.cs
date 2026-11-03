using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages;
public sealed class PackagePurchaseInput
{
    public Guid PackageVersionId { get; init; }
    public Guid ClientRequestId { get; init; }
}
