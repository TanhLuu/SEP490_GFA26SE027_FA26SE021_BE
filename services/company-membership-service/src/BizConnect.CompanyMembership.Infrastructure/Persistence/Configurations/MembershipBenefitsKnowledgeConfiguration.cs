using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

internal static class MembershipReferenceData
{
    public static T[] Read<T>(string section)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(
            "BizConnect.CompanyMembership.Infrastructure.SeedData.membership-benefits-knowledge.json")!;
        using var document = JsonDocument.Parse(stream);
        return document.RootElement.GetProperty(section).Deserialize<T[]>(new JsonSerializerOptions
        { PropertyNameCaseInsensitive = true, Converters = { new JsonStringEnumConverter() } })!;
    }
    public static void Columns<T>(EntityTypeBuilder<T> b) where T : class
    {
        foreach (var property in b.Metadata.GetProperties())
            property.SetColumnName(Regex.Replace(property.Name, "(?<!^)([A-Z])", "_$1").ToLowerInvariant());
    }
}
public sealed class MembershipBenefitDefinitionConfiguration : IEntityTypeConfiguration<MembershipBenefitDefinition>
{
    public void Configure(EntityTypeBuilder<MembershipBenefitDefinition> b)
    {
        b.ToTable("MembershipBenefitDefinition");
        b.HasKey(x => x.Code); b.Property(x => x.Code).HasMaxLength(80);
        b.Property(x => x.Name).HasMaxLength(150).IsRequired(); b.Property(x => x.Unit).HasMaxLength(80).IsRequired();
        b.Property(x => x.Description).HasMaxLength(4000); b.Property(x => x.EnforcedBy).HasMaxLength(100).IsRequired();
        b.Property(x => x.MeasureKind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.ResetPeriod).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.DefaultWhenUnset).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Version).IsConcurrencyToken();
        MembershipReferenceData.Columns(b); b.HasData(MembershipReferenceData.Read<MembershipBenefitDefinition>("benefits"));
    }
}
public sealed class MembershipPackageVersionBenefitConfiguration : IEntityTypeConfiguration<MembershipPackageVersionBenefit>
{
    public void Configure(EntityTypeBuilder<MembershipPackageVersionBenefit> b)
    {
        b.ToTable("MembershipPackageVersionBenefit", t => t.HasCheckConstraint("CK_VersionBenefit_limit", "limit_value IS NULL OR limit_value >= 0"));
        b.HasKey(x => new { x.PackageVersionId, x.BenefitCode }); b.Property(x => x.BenefitCode).HasMaxLength(80);
        b.Property(x => x.MeasureKind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.ResetPeriod).HasConversion<string>().HasMaxLength(20);
        b.HasOne<MembershipPackageVersion>().WithMany().HasForeignKey(x => x.PackageVersionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MembershipBenefitDefinition>().WithMany().HasForeignKey(x => x.BenefitCode).OnDelete(DeleteBehavior.Restrict);
        MembershipReferenceData.Columns(b);
    }
}
public sealed class MembershipBenefitUsageConfiguration : IEntityTypeConfiguration<MembershipBenefitUsage>
{
    public void Configure(EntityTypeBuilder<MembershipBenefitUsage> b)
    {
        b.ToTable("MembershipBenefitUsage", t => {
            t.HasCheckConstraint("CK_BenefitUsage_period", "period_end IS NULL OR period_end > period_start");
            t.HasCheckConstraint("CK_BenefitUsage_quantity", "requested_quantity > 0 AND used_snapshot >= 0 AND (limit_snapshot IS NULL OR limit_snapshot >= 0)");
        });
        b.HasKey(x => x.Id); b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.BenefitCode).HasMaxLength(80).IsRequired(); b.Property(x => x.SourceService).HasMaxLength(100).IsRequired();
        b.Property(x => x.SourceReference).HasMaxLength(200).IsRequired(); b.Property(x => x.OperationKey).HasMaxLength(64).IsRequired();
        b.Property(x => x.IdempotencyKey).HasMaxLength(100).IsRequired(); b.Property(x => x.DenialCode).HasMaxLength(100);
        b.HasIndex(x => x.IdempotencyKey).IsUnique(); b.HasIndex(x => x.ReleasesUsageId).IsUnique();
        b.HasIndex(x => new { x.OperationKey, x.CreatedAt });
        b.HasIndex(x => new { x.MembershipId, x.BenefitCode, x.PeriodStart });
        b.HasOne<Membership>().WithMany().HasForeignKey(x => x.MembershipId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MembershipPackageSubscription>().WithMany().HasForeignKey(x => x.SubscriptionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MembershipBenefitDefinition>().WithMany().HasForeignKey(x => x.BenefitCode).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MembershipBenefitUsage>().WithMany().HasForeignKey(x => x.ReleasesUsageId).OnDelete(DeleteBehavior.Restrict);
        MembershipReferenceData.Columns(b);
    }
}
public sealed class KnowledgeDocumentCategoryConfiguration : IEntityTypeConfiguration<KnowledgeDocumentCategory>
{
    public void Configure(EntityTypeBuilder<KnowledgeDocumentCategory> b)
    {
        b.ToTable("KnowledgeDocumentCategory"); b.HasKey(x => x.Code);
        b.Property(x => x.Code).HasMaxLength(80); b.Property(x => x.Name).HasMaxLength(150).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20); b.Property(x => x.Version).IsConcurrencyToken();
        MembershipReferenceData.Columns(b); b.HasData(MembershipReferenceData.Read<KnowledgeDocumentCategory>("categories"));
    }
}
public sealed class AssociationKnowledgeDocumentConfiguration : IEntityTypeConfiguration<AssociationKnowledgeDocument>
{
    public void Configure(EntityTypeBuilder<AssociationKnowledgeDocument> b)
    {
        b.ToTable("AssociationKnowledgeDocument", t => t.HasCheckConstraint("CK_KnowledgeDocument_status",
            "status IN ('PROCESSING','ACTIVE','FAILED','INACTIVE')"));
        b.HasKey(x => x.DocumentId); b.Property(x => x.DocumentId).ValueGeneratedNever();
        b.Property(x => x.Title).HasMaxLength(256).IsRequired(); b.Property(x => x.Category).HasMaxLength(80).IsRequired();
        b.Property(x => x.OriginalFileName).HasMaxLength(255).IsRequired(); b.Property(x => x.DetectedFileType).HasMaxLength(20);
        b.Property(x => x.Status).HasMaxLength(20).IsRequired(); b.Property(x => x.FailureCode).HasMaxLength(100);
        b.Property(x => x.Version).IsConcurrencyToken(); b.HasIndex(x => new { x.TenantId, x.Status });
        b.HasOne<KnowledgeDocumentCategory>().WithMany().HasForeignKey(x => x.Category).OnDelete(DeleteBehavior.Restrict);
        MembershipReferenceData.Columns(b);
    }
}
public sealed class AssociationAiPolicyConfiguration : IEntityTypeConfiguration<AssociationAiPolicy>
{
    public void Configure(EntityTypeBuilder<AssociationAiPolicy> b)
    {
        b.ToTable("AssociationAiPolicy"); b.HasKey(x => x.ScopeKey); b.Property(x => x.ScopeKey).HasMaxLength(40);
        b.Property(x => x.Disclaimer).HasMaxLength(4000).IsRequired(); b.Property(x => x.NoEvidenceMessage).HasMaxLength(4000).IsRequired();
        b.HasIndex(x => x.TenantId).IsUnique(); b.Property(x => x.Version).IsConcurrencyToken();
        MembershipReferenceData.Columns(b); b.HasData(MembershipReferenceData.Read<AssociationAiPolicy>("policies"));
    }
}
