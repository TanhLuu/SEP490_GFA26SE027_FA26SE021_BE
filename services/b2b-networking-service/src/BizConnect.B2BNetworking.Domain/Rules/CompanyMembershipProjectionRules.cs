using BizConnect.B2BNetworking.Domain.Entities;

namespace BizConnect.B2BNetworking.Domain.Rules;

public static class CompanyMembershipProjectionRules
{
    public static bool Apply(this CompanyMembershipProjection companyMembershipProjection, CompanyMembershipProjection incoming)
    {
        if (incoming.MembershipId != companyMembershipProjection.MembershipId) throw new ArgumentException("Projection identity mismatch.");
        if (!SourceVersionPolicy.ShouldApply(incoming.SourceVersion, companyMembershipProjection.SourceVersion)) return false;
        companyMembershipProjection.TenantId = incoming.TenantId;
        companyMembershipProjection.CompanyId = incoming.CompanyId;
        companyMembershipProjection.PackageId = incoming.PackageId;
        companyMembershipProjection.Status = incoming.Status;
        companyMembershipProjection.SourceVersion = incoming.SourceVersion;
        companyMembershipProjection.UpdatedAt = incoming.UpdatedAt;
        return true;
    }
}
