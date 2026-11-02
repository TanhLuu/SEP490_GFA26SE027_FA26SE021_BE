using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.B2B;
public sealed record B2BCompanySnapshot(Guid CompanyId, string DisplayName, string? Description, string? LogoObjectKey, string Status, long SourceVersion, DateTimeOffset UpdatedAt, IReadOnlyList<B2BIndustry> Industries, IReadOnlyList<B2BMembership> Memberships);
