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
