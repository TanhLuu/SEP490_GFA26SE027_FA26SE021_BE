using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class MembershipPackageVersionConfiguration : IEntityTypeConfiguration<MembershipPackageVersion>
{
    public void Configure(EntityTypeBuilder<MembershipPackageVersion> b)
    {
        b.ToTable("MembershipPackageVersion", t =>
        {
            t.HasCheckConstraint("CK_PackageVersion_price", "price > 0");
            t.HasCheckConstraint("CK_PackageVersion_cycle", "billing_cycle IN ('MONTHLY','YEARLY')");
        });
        b.HasKey(x => x.PackageVersionId);
        b.ToTable("MembershipPackageVersion", t =>
        {
            t.HasCheckConstraint("CK_PackageVersion_payable_price", "price BETWEEN 1000 AND 50000000 AND price = round(price,0)");
        });
        b.Property(x => x.PackageVersionId).HasColumnName("package_version_id").ValueGeneratedNever();
        b.Property(x => x.PackageId).HasColumnName("package_id");
        b.Property(x => x.Version).HasColumnName("version");
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(150).IsRequired();
        b.Property(x => x.Description).HasColumnName("description");
        b.Property(x => x.Price).HasColumnName("price").HasPrecision(18, 2);
        b.Property(x => x.BillingCycle).HasColumnName("billing_cycle").HasMaxLength(20).IsRequired();
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.Property(x => x.AiQuestionsPerMonth).HasColumnName("ai_questions_per_month");
        b.Property(x => x.ConnectionRequestsPerMonth).HasColumnName("connection_requests_per_month");
        b.Property(x => x.MeetingRequestsPerMonth).HasColumnName("meeting_requests_per_month");
        b.Property(x => x.MaxOpenBusinessNeeds).HasColumnName("max_open_business_needs");
        b.ToTable("MembershipPackageVersion", t => t.HasCheckConstraint("CK_PackageVersion_allowances", "(ai_questions_per_month IS NULL OR ai_questions_per_month >= 0) AND (connection_requests_per_month IS NULL OR connection_requests_per_month >= 0) AND (meeting_requests_per_month IS NULL OR meeting_requests_per_month >= 0) AND (max_open_business_needs IS NULL OR max_open_business_needs >= 0)"));
        b.HasIndex(x => new { x.PackageId, x.Version }).IsUnique();
        b.HasOne<MembershipPackage>().WithMany().HasForeignKey(x => x.PackageId).OnDelete(DeleteBehavior.Restrict);
    }
}
