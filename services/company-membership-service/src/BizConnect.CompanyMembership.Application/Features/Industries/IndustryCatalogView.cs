using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.Industries;

/// <summary>API shape of <see cref="Industry"/>: exactly the fields the entity serialized, so clients see no change.</summary>
public sealed record IndustryCatalogView(Guid IndustryId, string Code, string Name, ActiveStatus Status)
{
    public static IndustryCatalogView From(Industry x) => new(x.IndustryId, x.Code, x.Name, x.Status);
}
