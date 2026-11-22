using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Configurations;

public sealed class BusinessIntroductionConfiguration : IEntityTypeConfiguration<BusinessIntroduction>
{
    public void Configure(EntityTypeBuilder<BusinessIntroduction> builder)
    {
        builder.ToTable("BusinessIntroduction");
        builder.HasKey(x => x.IntroductionId);
        builder.Property(x => x.IntroducerType).HasMaxLength(30).IsRequired();
        builder.Property(x => x.Status).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Message).HasColumnType("text");
        builder.HasOne<BusinessNeed>().WithMany().HasForeignKey(x => x.BusinessNeedId).OnDelete(DeleteBehavior.Restrict);
        foreach (var property in builder.Metadata.GetProperties())
        {
            var scalar = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
            if (scalar == typeof(Guid)) property.SetColumnType("uuid");
            if (scalar == typeof(DateTimeOffset)) property.SetColumnType("timestamp with time zone");
        }
    }
}
