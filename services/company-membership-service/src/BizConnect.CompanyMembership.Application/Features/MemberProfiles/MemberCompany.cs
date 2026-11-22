using MediatR;

using BizConnect.CompanyMembership.Application.Features.Companies;
namespace BizConnect.CompanyMembership.Application.Features.MemberProfiles;
public sealed record MemberCompany(Guid CompanyId, string DisplayName, string LegalName, string TaxId, string? Description, string? LogoObjectKey, string? Email, string? Phone, string? Address, IReadOnlyList<IndustryView> Industries, DateOnly? FoundedDate = null, bool Verified = false);
