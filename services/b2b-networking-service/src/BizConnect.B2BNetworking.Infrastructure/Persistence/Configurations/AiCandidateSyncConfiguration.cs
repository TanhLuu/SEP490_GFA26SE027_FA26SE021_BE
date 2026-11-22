using BizConnect.B2BNetworking.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Configurations;

public sealed class AiCandidateSyncConfiguration : IEntityTypeConfiguration<AiCandidateSync>
{
    public void Configure(EntityTypeBuilder<AiCandidateSync> builder)
    {
        builder.ToTable("AiCandidateSync");
        builder.HasKey(x => new { x.TenantId, x.CompanyId });
        builder.Property(x => x.ProjectedVersion).HasMaxLength(64).IsRequired();
        foreach (var property in builder.Metadata.GetProperties())
        {
            var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
            if (type == typeof(Guid)) property.SetColumnType("uuid");
            if (type == typeof(DateTimeOffset)) property.SetColumnType("timestamp with time zone");
            if (type == typeof(long)) property.SetColumnType("bigint");
            if (type == typeof(double)) property.SetColumnType("double precision");
        }
    }
}
