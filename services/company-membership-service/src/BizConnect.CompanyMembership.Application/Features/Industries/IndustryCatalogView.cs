using System.Security.Cryptography;
using System.Text;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.Industries;

public sealed record IndustryCatalogView(Guid IndustryId, string Code, string Name, ActiveStatus Status, string Version)
{
    public static IndustryCatalogView From(Industry x) => new(x.IndustryId, x.Code, x.Name, x.Status, VersionOf(x));

    public static void RequireCurrent(Industry item, string? version) =>
        Rules.Require(version == VersionOf(item), 409, "INDUSTRY_VERSION_CONFLICT");

    // The catalog has no revision column. Compare the editable snapshot under the catalog lock.
    private static string VersionOf(Industry item) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"{item.IndustryId:N}|{item.Code}|{item.Status}|{item.Name}")));
}
