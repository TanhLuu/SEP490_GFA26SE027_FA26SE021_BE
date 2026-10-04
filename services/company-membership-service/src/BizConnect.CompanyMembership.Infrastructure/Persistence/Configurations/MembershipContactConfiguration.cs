using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class MembershipContactConfiguration : IEntityTypeConfiguration<MembershipContact>
{
    public void Configure(EntityTypeBuilder<MembershipContact> builder)
    {
        builder.ToTable("MembershipContact");
        builder.HasKey(entity => entity.MembershipContactId);
        builder.Property(entity => entity.MembershipContactId).HasColumnName("membership_contact_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.MembershipId).HasColumnName("membership_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.AccountId).HasColumnName("account_id").HasColumnType("uuid");
        builder.Property(entity => entity.FullName).HasColumnName("full_name").HasColumnType("varchar(150)").IsRequired().HasMaxLength(150);
        builder.Property(entity => entity.PositionTitle).HasColumnName("position_title").HasColumnType("varchar(150)").HasMaxLength(150);
        builder.Property(entity => entity.Email).HasColumnName("email").HasColumnType("varchar(320)").HasMaxLength(320);
        builder.Property(entity => entity.Phone).HasColumnName("phone").HasColumnType("varchar(30)").HasMaxLength(30);
        builder.Property(entity => entity.IsPrimary).HasColumnName("is_primary").HasColumnType("boolean").IsRequired();
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired();
        builder.HasOne<Membership>().WithMany().HasForeignKey(entity => entity.MembershipId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => entity.MembershipId);
        builder.HasIndex(entity => entity.MembershipId, "IX_MembershipContact_Primary")
            .IsUnique().HasFilter("\"is_primary\" = TRUE");
    }
}
