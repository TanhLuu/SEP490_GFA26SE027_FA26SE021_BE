using BizConnect.BillingPayment.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Configurations;
public sealed class ChargeRuleConfiguration : IEntityTypeConfiguration<ChargeRule>
{
    public void Configure(EntityTypeBuilder<ChargeRule> builder)
    {
        builder.ToTable("ChargeRule", table =>
        {
            table.HasCheckConstraint("CK_ChargeRule_charge_type", "\"charge_type\" IN ('MEMBERSHIP_FEE', 'EVENT_FEE')");
            table.HasCheckConstraint("CK_ChargeRule_billing_cycle", "\"billing_cycle\" IN ('ONE_TIME', 'MONTHLY', 'YEARLY', 'TERM')");
            table.HasCheckConstraint("CK_ChargeRule_status", "\"status\" IN ('ACTIVE', 'INACTIVE')");
            table.HasCheckConstraint("CK_ChargeRule_amount", "\"amount\" > 0");
            table.HasCheckConstraint("CK_ChargeRule_effective_period", "\"effective_to\" IS NULL OR \"effective_to\" > \"effective_from\"");
        });
        builder.HasKey(entity => entity.ChargeRuleId);
        builder.ToTable("ChargeRule", t =>
        {
            t.HasCheckConstraint("CK_ChargeRule_payable_amount", "amount BETWEEN 1000 AND 50000000 AND amount = round(amount,0)");
        });
        builder.Property(entity => entity.ChargeRuleId).HasColumnName("charge_rule_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.TenantId).HasColumnName("tenant_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.ChargeType).HasColumnName("charge_type").HasColumnType("character varying(30)").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(entity => entity.SourceRefId).HasColumnName("source_ref_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.Amount).HasColumnName("amount").HasColumnType("numeric(18,2)").IsRequired();
        builder.Property(entity => entity.BillingCycle).HasColumnName("billing_cycle").HasColumnType("character varying(20)").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(entity => entity.EffectiveFrom).HasColumnName("effective_from").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(entity => entity.EffectiveTo).HasColumnName("effective_to").HasColumnType("timestamp with time zone");
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("character varying(20)").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.HasIndex(entity => new { entity.TenantId, entity.ChargeType, entity.SourceRefId, entity.EffectiveFrom });
    }
}
