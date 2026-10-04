using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class MemberOfferConfiguration : IEntityTypeConfiguration<MemberOffer>
{
    public void Configure(EntityTypeBuilder<MemberOffer> builder)
    {
        builder.ToTable("MemberOffer", table =>
        {
            table.HasCheckConstraint("CK_MemberOffer_status", "\"status\" IN ('DRAFT', 'ACTIVE', 'EXPIRED', 'ARCHIVED')");
        });
        builder.HasKey(entity => entity.MemberOfferId);
        builder.Property(entity => entity.MemberOfferId).HasColumnName("member_offer_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.MembershipId).HasColumnName("membership_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.Title).HasColumnName("title").HasColumnType("varchar(200)").IsRequired().HasMaxLength(200);
        builder.Property(entity => entity.Description).HasColumnName("description").HasColumnType("text").IsRequired();
        builder.Property(entity => entity.ValidFrom).HasColumnName("valid_from").HasColumnType("timestamptz");
        builder.Property(entity => entity.ValidTo).HasColumnName("valid_to").HasColumnType("timestamptz");
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("varchar(20)").HasConversion<string>().IsRequired().HasMaxLength(20);
        builder.Property(entity => entity.CreatedByAccountId).HasColumnName("created_by_account_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(entity => entity.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz").IsRequired();
        builder.HasOne<Membership>().WithMany().HasForeignKey(entity => entity.MembershipId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => new { entity.MembershipId, entity.Status, entity.ValidTo });
    }
}
