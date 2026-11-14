using BizConnect.B2BNetworking.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

internal static class AdminActivityModel
{
    public static void Configure(ModelBuilder modelBuilder) => modelBuilder.Entity<AdminActivity>(entity =>
    {
        entity.ToTable("AdminActivity");
        entity.HasKey(x => x.AdminActivityId);
        entity.Property(x => x.Action).HasMaxLength(80).IsRequired();
        entity.Property(x => x.ResourceType).HasMaxLength(60).IsRequired();
        entity.HasIndex(x => new { x.TenantId, x.AdminActivityId });
    });
}
