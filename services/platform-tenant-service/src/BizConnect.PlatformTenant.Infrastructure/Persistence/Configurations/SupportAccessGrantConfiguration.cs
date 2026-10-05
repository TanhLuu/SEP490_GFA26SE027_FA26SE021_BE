using BizConnect.PlatformTenant.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class SupportAccessGrantConfiguration
    : IEntityTypeConfiguration<SupportAccessGrant>
{
    public void Configure(EntityTypeBuilder<SupportAccessGrant> builder)
    {
        builder.ToTable("support_access_grants");
        builder.HasKey(item => item.GrantId);
        builder.Property(item => item.GrantId).HasColumnName("grant_id").ValueGeneratedNever();
        builder.Property(item => item.SupportRequestId).HasColumnName("support_request_id");
        builder.Property(item => item.GrantedToAccountId).HasColumnName("granted_to_account_id");
        builder.Property(item => item.ScopeCode).HasColumnName("scope_code").HasMaxLength(150).IsRequired();
        builder.Property(item => item.Reason).HasColumnName("reason").IsRequired();
        builder.Property(item => item.GrantedAt).HasColumnName("granted_at").HasColumnType("timestamp with time zone");
        builder.Property(item => item.ExpiresAt).HasColumnName("expires_at").HasColumnType("timestamp with time zone");
        builder.Property(item => item.RevokedAt).HasColumnName("revoked_at").HasColumnType("timestamp with time zone");
        builder.HasOne(item => item.SupportRequest)
            .WithMany(request => request.AccessGrants)
            .HasForeignKey(item => item.SupportRequestId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(item => new
        { item.SupportRequestId, item.GrantedToAccountId, item.ScopeCode, item.ExpiresAt })
            .HasDatabaseName("ix_support_access_grants_request_account_scope_expiry");
    }
}
