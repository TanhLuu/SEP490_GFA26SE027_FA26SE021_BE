using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class AdminActivityConfiguration : IEntityTypeConfiguration<AdminActivity>
{
    public void Configure(EntityTypeBuilder<AdminActivity> entity)
    {
        entity.ToTable("admin_activity");
        entity.HasKey(x => x.AdminActivityId);
        entity.Property(x => x.AdminActivityId).HasColumnName("admin_activity_id");
        entity.Property(x => x.TenantId).HasColumnName("tenant_id");
        entity.Property(x => x.Action).HasColumnName("action").HasMaxLength(80).IsRequired();
        entity.Property(x => x.ResourceType).HasColumnName("resource_type").HasMaxLength(60).IsRequired();
        entity.Property(x => x.ResourceId).HasColumnName("resource_id");
        entity.Property(x => x.ActorAccountId).HasColumnName("actor_account_id");
        entity.Property(x => x.OccurredAt).HasColumnName("occurred_at");
        entity.HasIndex(x => new { x.TenantId, x.AdminActivityId });
    }
}
