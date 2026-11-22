using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class MembershipPackagePromotionConfiguration : IEntityTypeConfiguration<MembershipPackagePromotion>
{
    public void Configure(EntityTypeBuilder<MembershipPackagePromotion> b)
    {
        b.ToTable("MembershipPackagePromotion", t =>
        {
            t.HasCheckConstraint("CK_PackagePromotion_type", "discount_type IN ('PERCENT','AMOUNT')");
            t.HasCheckConstraint("CK_PackagePromotion_value", "discount_value > 0 AND (discount_type = 'AMOUNT' OR discount_value < 100) AND (max_discount_amount IS NULL OR (discount_type = 'PERCENT' AND max_discount_amount > 0))");
            t.HasCheckConstraint("CK_PackagePromotion_kind", "applies_to_new_purchase OR applies_to_renewal");
            t.HasCheckConstraint("CK_PackagePromotion_period", "ends_at > starts_at");
            t.HasCheckConstraint("CK_PackagePromotion_limit", "redemption_limit IS NULL OR redemption_limit > 0");
        });
        b.HasKey(x => x.PromotionId);
        b.ToTable("MembershipPackagePromotion", t =>
        {
            t.HasCheckConstraint("CK_PackagePromotion_whole_money", "(discount_type <> 'AMOUNT' OR discount_value = round(discount_value,0)) AND (max_discount_amount IS NULL OR max_discount_amount = round(max_discount_amount,0))");
        });
        b.Property(x => x.PromotionId).HasColumnName("promotion_id").ValueGeneratedNever();
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.PackageId).HasColumnName("package_id");
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(150).IsRequired();
        b.Property(x => x.DiscountType).HasColumnName("discount_type").HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.DiscountValue).HasColumnName("discount_value").HasPrecision(18, 2);
        b.Property(x => x.MaxDiscountAmount).HasColumnName("max_discount_amount").HasPrecision(18, 2);
        b.Property(x => x.AppliesToNewPurchase).HasColumnName("applies_to_new_purchase");
        b.Property(x => x.AppliesToRenewal).HasColumnName("applies_to_renewal");
        b.Property(x => x.StartsAt).HasColumnName("starts_at");
        b.Property(x => x.EndsAt).HasColumnName("ends_at");
        b.Property(x => x.RedemptionLimit).HasColumnName("redemption_limit");
        b.Property(x => x.EndedAt).HasColumnName("ended_at");
        b.Property(x => x.CreatedByAccountId).HasColumnName("created_by_account_id");
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        b.HasIndex(x => new { x.TenantId, x.PackageId, x.StartsAt });
        b.HasOne<MembershipPackage>().WithMany().HasForeignKey(x => x.PackageId).OnDelete(DeleteBehavior.Restrict);
    }
}
