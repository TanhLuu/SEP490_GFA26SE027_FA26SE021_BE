namespace BizConnect.B2BNetworking.Domain;

public static class SourceVersionPolicy
{
    public static bool ShouldApply(long incoming, long stored) => incoming > stored;
}

public sealed class CompanySearchProjection
{
    public bool Apply(CompanySearchProjection incoming)
    {
        if (incoming.CompanyId != CompanyId) throw new ArgumentException("Projection identity mismatch.");
        if (!SourceVersionPolicy.ShouldApply(incoming.SourceVersion, SourceVersion)) return false;
        DisplayName = incoming.DisplayName;
        Description = incoming.Description;
        LogoObjectKey = incoming.LogoObjectKey;
        ProfileVisibility = incoming.ProfileVisibility;
        Status = incoming.Status;
        SourceVersion = incoming.SourceVersion;
        UpdatedAt = incoming.UpdatedAt;
        return true;
    }

    public Guid CompanyId { get; set; }
    public string DisplayName { get; set; } = "";
    public string? Description { get; set; }
    public string? LogoObjectKey { get; set; }
    public string ProfileVisibility { get; set; } = "";
    public string Status { get; set; } = "";
    public long SourceVersion { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class CompanyIndustryProjection
{
    public Guid CompanyId { get; set; }
    public Guid IndustryId { get; set; }
    public string IndustryName { get; set; } = "";
    public bool IsPrimary { get; set; }
}

public sealed class CompanyCapabilityProjection
{
    public bool Apply(CompanyCapabilityProjection incoming)
    {
        if (incoming.CapabilityId != CapabilityId) throw new ArgumentException("Projection identity mismatch.");
        if (!SourceVersionPolicy.ShouldApply(incoming.SourceVersion, SourceVersion)) return false;
        CompanyId = incoming.CompanyId;
        Name = incoming.Name;
        Description = incoming.Description;
        VisibilityLevel = incoming.VisibilityLevel;
        Status = incoming.Status;
        SourceVersion = incoming.SourceVersion;
        UpdatedAt = incoming.UpdatedAt;
        return true;
    }

    public Guid CapabilityId { get; set; }
    public Guid CompanyId { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string VisibilityLevel { get; set; } = "";
    public string Status { get; set; } = "";
    public long SourceVersion { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class CompanyMembershipProjection
{
    public bool Apply(CompanyMembershipProjection incoming)
    {
        if (incoming.MembershipId != MembershipId) throw new ArgumentException("Projection identity mismatch.");
        if (!SourceVersionPolicy.ShouldApply(incoming.SourceVersion, SourceVersion)) return false;
        TenantId = incoming.TenantId;
        CompanyId = incoming.CompanyId;
        PackageId = incoming.PackageId;
        Status = incoming.Status;
        SourceVersion = incoming.SourceVersion;
        UpdatedAt = incoming.UpdatedAt;
        return true;
    }

    public Guid MembershipId { get; set; }
    public Guid TenantId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid? PackageId { get; set; }
    public string Status { get; set; } = "";
    public long SourceVersion { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
