using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages;
public sealed record ChangeMembershipPackageInput(Guid PackageVersionId, Guid ClientRequestId, bool AcceptRemainingTimeLoss = false);
