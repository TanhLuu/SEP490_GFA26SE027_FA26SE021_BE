using BizConnect.IAM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.IAM.Infrastructure.Persistence.Configurations;

public sealed class AccessInvitationConfiguration : IEntityTypeConfiguration<AccessInvitation>
{
    public void Configure(EntityTypeBuilder<AccessInvitation> builder)
    {
        builder.ToTable("access_invitation", table =>
        {
            table.HasCheckConstraint("ck_access_invitation_target_scope_type", "target_scope_type IN ('TENANT', 'UNIT', 'COMPANY')");
            table.HasCheckConstraint("ck_access_invitation_status", "status IN ('PENDING', 'ACCEPTED', 'CANCELLED', 'EXPIRED')");
        });
        builder.HasKey(x => x.InvitationId).HasName("pk_access_invitation");
        builder.Property(x => x.InvitationId).HasColumnName("invitation_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.InviterAccountId).HasColumnName("inviter_account_id").HasColumnType("uuid").IsRequired();
        builder.Property(x => x.InviteeEmail).HasColumnName("invitee_email").HasColumnType("character varying(320)").HasMaxLength(320).IsRequired();
        builder.Property(x => x.RoleId).HasColumnName("role_id").HasColumnType("uuid").IsRequired();
        builder.Property(x => x.TargetScopeType).HasColumnName("target_scope_type").HasConversion<string>().HasMaxLength(20).HasColumnType("character varying(20)").IsRequired();
        builder.Property(x => x.TargetScopeId).HasColumnName("target_scope_id").HasColumnType("uuid").IsRequired();
        builder.Property(x => x.TokenHash).HasColumnName("token_hash").HasColumnType("bytea").IsRequired();
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).HasColumnType("character varying(20)").IsRequired();
        builder.Property(x => x.ExpiresAt).HasColumnName("expires_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(x => x.AcceptedByAccountId).HasColumnName("accepted_by_account_id").HasColumnType("uuid");
        builder.Property(x => x.AcceptedAt).HasColumnName("accepted_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.CancelledAt).HasColumnName("cancelled_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(x => x.Version).HasColumnName("version").HasColumnType("bigint").IsRequired().HasDefaultValue(0L).IsConcurrencyToken();
        builder.HasOne<Account>().WithMany().HasForeignKey(x => x.InviterAccountId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_access_invitation_inviter_account_id");
        builder.HasOne<Role>().WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_access_invitation_role_id");
        builder.HasOne<Account>().WithMany().HasForeignKey(x => x.AcceptedByAccountId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_access_invitation_accepted_by_account_id");
        builder.HasIndex(x => x.TokenHash).HasDatabaseName("ux_access_invitation_token_hash").IsUnique();
        builder.HasIndex(x => x.InviteeEmail).HasDatabaseName("ix_access_invitation_invitee_email");
        builder.HasIndex(x => new { x.Status, x.ExpiresAt }).HasDatabaseName("ix_access_invitation_status_expires_at");
        builder.HasIndex(x => new { x.TargetScopeType, x.TargetScopeId }).HasDatabaseName("ix_access_invitation_target_scope_type_target_scope_id");
        builder.HasIndex(x => x.InviterAccountId).HasDatabaseName("ix_access_invitation_inviter_account_id");
        builder.HasIndex(x => x.RoleId).HasDatabaseName("ix_access_invitation_role_id");
        builder.HasIndex(x => x.AcceptedByAccountId).HasDatabaseName("ix_access_invitation_accepted_by_account_id");
    }
}
