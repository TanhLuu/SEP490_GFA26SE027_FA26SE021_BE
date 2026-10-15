using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class MembershipPackageVersionConfiguration : IEntityTypeConfiguration<MembershipPackageVersion>
{
    public void Configure(EntityTypeBuilder<MembershipPackageVersion> b)
    {
        b.ToTable("MembershipPackageVersion", t => {
            t.HasCheckConstraint("CK_PackageVersion_price", "price > 0");
            t.HasCheckConstraint("CK_PackageVersion_cycle", "billing_cycle IN ('MONTHLY','YEARLY')");
        });
        b.HasKey(x => x.PackageVersionId);
        b.Property(x => x.PackageVersionId).HasColumnName("package_version_id").ValueGeneratedNever();
        b.Property(x => x.PackageId).HasColumnName("package_id");
        b.Property(x => x.Version).HasColumnName("version");
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(150).IsRequired();
        b.Property(x => x.Description).HasColumnName("description");
        b.Property(x => x.Benefits).HasColumnName("benefits").IsRequired();
        b.Property(x => x.Price).HasColumnName("price").HasPrecision(18,2);
        b.Property(x => x.BillingCycle).HasColumnName("billing_cycle").HasMaxLength(20).IsRequired();
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.HasIndex(x => new { x.PackageId, x.Version }).IsUnique();
        b.HasOne<MembershipPackage>().WithMany().HasForeignKey(x => x.PackageId).OnDelete(DeleteBehavior.Restrict);
    }
}
public sealed class MembershipPackageSubscriptionConfiguration : IEntityTypeConfiguration<MembershipPackageSubscription>
{
    public void Configure(EntityTypeBuilder<MembershipPackageSubscription> b)
    {
        b.ToTable("MembershipPackageSubscription", t => {
            t.HasCheckConstraint("CK_PackageSubscription_status", "status IN ('PENDING','PAID','VOID')");
            t.HasCheckConstraint("CK_PackageSubscription_term", "(status = 'PAID' AND starts_at IS NOT NULL AND ends_at IS NOT NULL AND ends_at > starts_at) OR (status <> 'PAID' AND starts_at IS NULL AND ends_at IS NULL)");
        });
        b.HasKey(x => x.SubscriptionId);
        b.Property(x => x.SubscriptionId).HasColumnName("subscription_id").ValueGeneratedNever();
        b.Property(x => x.MembershipId).HasColumnName("membership_id");
        b.Property(x => x.PackageVersionId).HasColumnName("package_version_id");
        b.Property(x => x.ClientRequestId).HasColumnName("client_request_id");
        b.Property(x => x.BillingInvoiceId).HasColumnName("billing_invoice_id");
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).IsRequired();
        b.Property(x => x.DueAt).HasColumnName("due_at");
        b.Property(x => x.StartsAt).HasColumnName("starts_at");
        b.Property(x => x.EndsAt).HasColumnName("ends_at");
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.HasIndex(x => new { x.MembershipId, x.ClientRequestId }).IsUnique();
        b.HasIndex(x => x.MembershipId).IsUnique().HasFilter("status = 'PENDING'");
        b.HasIndex(x => x.BillingInvoiceId).IsUnique();
        b.HasOne<Membership>().WithMany().HasForeignKey(x => x.MembershipId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MembershipPackageVersion>().WithMany().HasForeignKey(x => x.PackageVersionId).OnDelete(DeleteBehavior.Restrict);
    }
}
