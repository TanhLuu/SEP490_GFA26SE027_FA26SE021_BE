using BizConnect.B2BNetworking.Domain.Entities;

namespace BizConnect.B2BNetworking.Domain.Rules;

public static class CompanySearchProjectionRules
{
    public static bool Apply(this CompanySearchProjection companySearchProjection, CompanySearchProjection incoming)
    {
        if (incoming.CompanyId != companySearchProjection.CompanyId) throw new ArgumentException("Projection identity mismatch.");
        if (!SourceVersionPolicy.ShouldApply(incoming.SourceVersion, companySearchProjection.SourceVersion)) return false;
        companySearchProjection.DisplayName = incoming.DisplayName;
        companySearchProjection.Description = incoming.Description;
        companySearchProjection.LogoObjectKey = incoming.LogoObjectKey;
        companySearchProjection.Status = incoming.Status;
        companySearchProjection.SourceVersion = incoming.SourceVersion;
        companySearchProjection.UpdatedAt = incoming.UpdatedAt;
        return true;
    }
}
