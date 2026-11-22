using BizConnect.IAM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.IAM.Infrastructure.Persistence.Configurations;

public sealed class PasswordCredentialConfiguration : IEntityTypeConfiguration<PasswordCredential>
{
    public void Configure(EntityTypeBuilder<PasswordCredential> builder)
    {
        builder.ToTable("password_credential", table =>
        {
            table.HasCheckConstraint("ck_password_credential_structure_1", "credential_version >= 1");
        });
        builder.HasKey(x => x.AccountId).HasName("pk_password_credential");
        builder.Property(x => x.AccountId).HasColumnName("account_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.PasswordHash).HasColumnName("password_hash").HasColumnType("character varying(255)").HasMaxLength(255).IsRequired();
        builder.Property(x => x.Algorithm).HasColumnName("algorithm").HasColumnType("character varying(50)").HasMaxLength(50).IsRequired();
        builder.Property(x => x.PasswordChangedAt).HasColumnName("password_changed_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(x => x.MustChangePassword).HasColumnName("must_change_password").HasColumnType("boolean").IsRequired().HasDefaultValue(false).HasSentinel(false);
        builder.Property(x => x.CredentialVersion).HasColumnName("credential_version").HasColumnType("bigint").IsRequired().HasDefaultValue(1L).HasSentinel(1L);
        builder.HasOne<Account>().WithOne().HasForeignKey<PasswordCredential>(x => x.AccountId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_password_credential_account_id");
    }
}
