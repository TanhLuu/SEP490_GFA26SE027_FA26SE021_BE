using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Companies;

/// <summary>API shape of <see cref="CompanyIndustry"/>: exactly the fields the entity serialized, so clients see no change.</summary>
public sealed record CompanyIndustryView(Guid CompanyId, Guid IndustryId)
{
    public static CompanyIndustryView From(CompanyIndustry x) => new(x.CompanyId, x.IndustryId);
}
