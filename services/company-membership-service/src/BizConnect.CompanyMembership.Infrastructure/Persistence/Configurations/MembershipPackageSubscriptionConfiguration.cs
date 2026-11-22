using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class MembershipPackageSubscriptionConfiguration : IEntityTypeConfiguration<MembershipPackageSubscription>
{
    public void Configure(EntityTypeBuilder<MembershipPackageSubscription> b)
    {
        b.ToTable("MembershipPackageSubscription", t =>
        {
            t.HasCheckConstraint("CK_PackageSubscription_status", "status IN ('PENDING','PAID','VOID')");
            t.HasCheckConstraint("CK_PackageSubscription_operation", "operation IN ('PURCHASE','RENEW','CHANGE_PLAN')");
            t.HasCheckConstraint("CK_PackageSubscription_replaced", "replaced_at IS NULL OR (status = 'PAID' AND replaced_at >= starts_at AND replaced_at <= ends_at)");
            t.HasCheckConstraint("CK_PackageSubscription_term", "(status = 'PAID' AND starts_at IS NOT NULL AND ends_at IS NOT NULL AND ends_at > starts_at) OR (status <> 'PAID' AND starts_at IS NULL AND ends_at IS NULL)");
            t.HasCheckConstraint("CK_PackageSubscription_kind", "purchase_kind IS NULL OR purchase_kind IN ('NEW_PURCHASE','RENEWAL')");
            t.HasCheckConstraint("CK_PackageSubscription_promotion", "discount_amount >= 0 AND ((promotion_id IS NULL AND promotion_name IS NULL AND discount_amount = 0) OR (promotion_id IS NOT NULL AND promotion_name IS NOT NULL AND discount_amount > 0))");
        });
        b.HasKey(x => x.SubscriptionId);
        b.Property(x => x.SubscriptionId).HasColumnName("subscription_id").ValueGeneratedNever();
        b.Property(x => x.MembershipId).HasColumnName("membership_id");
        b.Property(x => x.PackageVersionId).HasColumnName("package_version_id");
        b.Property(x => x.ClientRequestId).HasColumnName("client_request_id");
        b.Property(x => x.BillingInvoiceId).HasColumnName("billing_invoice_id");
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.DueAt).HasColumnName("due_at");
        b.Property(x => x.StartsAt).HasColumnName("starts_at");
        b.Property(x => x.EndsAt).HasColumnName("ends_at");
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.Property(x => x.Operation).HasColumnName("operation").HasConversion<string>().HasMaxLength(20).HasDefaultValue(MembershipPackageOperation.PURCHASE);
        b.Property(x => x.ReplacedAt).HasColumnName("replaced_at");
        b.Property(x => x.PurchaseKind).HasColumnName("purchase_kind").HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.PromotionId).HasColumnName("promotion_id");
        b.Property(x => x.PromotionName).HasColumnName("promotion_name").HasMaxLength(150);
        b.Property(x => x.DiscountAmount).HasColumnName("discount_amount").HasPrecision(18, 2).HasDefaultValue(0m);
        b.HasIndex(x => x.PromotionId);
        b.HasOne<MembershipPackagePromotion>().WithMany().HasForeignKey(x => x.PromotionId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.MembershipId, x.ClientRequestId }).IsUnique();
        b.HasIndex(x => x.MembershipId).IsUnique().HasFilter("status = 'PENDING'");
        b.HasIndex(x => x.BillingInvoiceId).IsUnique();
        b.HasOne<Membership>().WithMany().HasForeignKey(x => x.MembershipId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MembershipPackageVersion>().WithMany().HasForeignKey(x => x.PackageVersionId).OnDelete(DeleteBehavior.Restrict);
    }
}
