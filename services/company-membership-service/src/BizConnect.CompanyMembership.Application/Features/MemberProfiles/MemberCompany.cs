using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MemberProfiles;
public sealed record MemberCompany(Guid CompanyId, string DisplayName, string LegalName, string TaxId, string? Description, string? LogoObjectKey, string? Email, string? Phone, string? Address, IReadOnlyList<IndustryView> Industries);
