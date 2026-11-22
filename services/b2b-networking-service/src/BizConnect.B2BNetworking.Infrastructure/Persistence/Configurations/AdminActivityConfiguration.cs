using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.B2BNetworking.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Configurations;

public sealed class AdminActivityConfiguration : IEntityTypeConfiguration<AdminActivity>
{
    public void Configure(EntityTypeBuilder<AdminActivity> builder)
    {
        builder.ToTable("AdminActivity");
        builder.HasKey(x => x.AdminActivityId);
        builder.Property(x => x.Action).HasMaxLength(80).IsRequired();
        builder.Property(x => x.ResourceType).HasMaxLength(60).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.AdminActivityId });
    }
}
