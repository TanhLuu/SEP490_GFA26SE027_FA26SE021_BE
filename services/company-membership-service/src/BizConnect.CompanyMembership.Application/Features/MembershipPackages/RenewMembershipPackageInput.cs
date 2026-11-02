using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages;
public sealed record RenewMembershipPackageInput(Guid ExpectedPackageVersionId, Guid ExpectedSubscriptionId, Guid ClientRequestId);
