using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages;
public sealed record ChangeMembershipPackageInput(Guid PackageVersionId, Guid ClientRequestId, bool AcceptRemainingTimeLoss = false);
