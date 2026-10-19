using BizConnect.IAM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.IAM.Infrastructure.Persistence.Configurations;

public sealed class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.ToTable("account", table =>
        {
            table.HasCheckConstraint("ck_account_status", "status IN ('PENDING_VERIFICATION', 'ACTIVE', 'LOCKED', 'SUSPENDED', 'DEACTIVATED')");
            table.HasCheckConstraint("ck_account_creation_source", "creation_source IN ('SELF_REGISTRATION', 'INVITATION', 'BOOTSTRAP')");
        });
        builder.HasKey(x => x.AccountId).HasName("pk_account");
        builder.ToTable("account", t => {
            t.HasCheckConstraint("ck_account_phone_format", "phone IS NULL OR (length(phone) = 10 AND replace(replace(replace(replace(replace(replace(replace(replace(replace(replace(phone,'0',''),'1',''),'2',''),'3',''),'4',''),'5',''),'6',''),'7',''),'8',''),'9','') = '' AND phone LIKE '0%')");
        });
        builder.Property(x => x.AccountId).HasColumnName("account_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.Email).HasColumnName("email").HasColumnType("character varying(320)").HasMaxLength(320).IsRequired();
        builder.Property(x => x.DisplayName).HasColumnName("display_name").HasColumnType("character varying(150)").HasMaxLength(150).IsRequired();
        builder.Property(x => x.Phone).HasColumnName("phone").HasColumnType("character varying(30)").HasMaxLength(30);
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30).HasColumnType("character varying(30)").IsRequired();
        builder.Property(x => x.EmailVerifiedAt).HasColumnName("email_verified_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.CreationSource).HasColumnName("creation_source").HasConversion<string>().HasMaxLength(30).HasColumnType("character varying(30)").IsRequired();
        builder.Property(x => x.CreatedByAccountId).HasColumnName("created_by_account_id").HasColumnType("uuid");
        builder.Property(x => x.StatusChangedAt).HasColumnName("status_changed_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(x => x.StatusReason).HasColumnName("status_reason").HasColumnType("character varying(500)").HasMaxLength(500);
        builder.Property(x => x.StatusChangedByAccountId).HasColumnName("status_changed_by_account_id").HasColumnType("uuid");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(x => x.Version).HasColumnName("version").HasColumnType("bigint").IsRequired().HasDefaultValue(0L).IsConcurrencyToken();
        builder.HasOne<Account>().WithMany().HasForeignKey(x => x.CreatedByAccountId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_account_created_by_account_id");
        builder.HasOne<Account>().WithMany().HasForeignKey(x => x.StatusChangedByAccountId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_account_status_changed_by_account_id");
        builder.HasIndex(x => x.Status).HasDatabaseName("ix_account_status");
        builder.HasIndex(x => x.CreatedByAccountId).HasDatabaseName("ix_account_created_by_account_id");
        // lower(email) uniqueness is created explicitly in InitialIamSchema (expression index).
    }
}
