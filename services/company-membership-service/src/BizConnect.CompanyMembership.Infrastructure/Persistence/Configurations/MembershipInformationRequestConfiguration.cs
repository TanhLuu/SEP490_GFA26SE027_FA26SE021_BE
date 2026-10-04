using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class MembershipInformationRequestConfiguration : IEntityTypeConfiguration<MembershipInformationRequest>
{
    public void Configure(EntityTypeBuilder<MembershipInformationRequest> builder)
    {
        builder.ToTable("MembershipInformationRequest", table =>
        {
            table.HasCheckConstraint("CK_MembershipInformationRequest_status", "\"status\" IN ('OPEN', 'RESPONDED', 'CLOSED')");
        });
        builder.HasKey(entity => entity.InformationRequestId);
        builder.Property(entity => entity.InformationRequestId).HasColumnName("information_request_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.ApplicationId).HasColumnName("application_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.RequestedByAccountId).HasColumnName("requested_by_account_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.Message).HasColumnName("message").HasColumnType("text").IsRequired();
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("varchar(20)").HasConversion<string>().IsRequired().HasMaxLength(20);
        builder.Property(entity => entity.RequestedAt).HasColumnName("requested_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(entity => entity.RespondedAt).HasColumnName("responded_at").HasColumnType("timestamptz");
        builder.Property(entity => entity.ResponseMessage).HasColumnName("response_message").HasColumnType("text");
        builder.HasOne<MembershipApplication>().WithMany().HasForeignKey(entity => entity.ApplicationId).OnDelete(DeleteBehavior.Restrict);
    }
}
