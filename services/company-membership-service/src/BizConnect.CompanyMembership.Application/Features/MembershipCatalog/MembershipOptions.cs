namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
public sealed record MembershipOptions(IReadOnlyList<MembershipPackageView> Packages, string AuthoritativeFeeStatus, string TenantValidationStatus);
