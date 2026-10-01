using BizConnect.PlatformTenant.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class AssociationRegistrationInformationRequestConfiguration
    : IEntityTypeConfiguration<AssociationRegistrationInformationRequest>
{
    public void Configure(EntityTypeBuilder<AssociationRegistrationInformationRequest> builder)
    {
        builder.ToTable("association_registration_information_requests");
        builder.HasKey(request => request.InformationRequestId);

        builder.Property(request => request.InformationRequestId)
            .HasColumnName("information_request_id")
            .ValueGeneratedNever();
        builder.Property(request => request.AssociationRegistrationId)
            .HasColumnName("association_registration_id")
            .IsRequired();
        builder.Property(request => request.RequestedByAccountId)
            .HasColumnName("requested_by_account_id")
            .IsRequired();
        builder.Property(request => request.RequestMessage)
            .HasColumnName("request_message")
            .IsRequired();
        builder.Property(request => request.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();
        builder.Property(request => request.RequestedAt)
            .HasColumnName("requested_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();
        builder.Property(request => request.RespondedAt)
            .HasColumnName("responded_at")
            .HasColumnType("timestamp with time zone");
        builder.Property(request => request.ResponseMessage)
            .HasColumnName("response_message");
        builder.Property(request => request.ClosedAt)
            .HasColumnName("closed_at")
            .HasColumnType("timestamp with time zone");

        builder.HasOne(request => request.Registration)
            .WithMany(registration => registration.InformationRequests)
            .HasForeignKey(request => request.AssociationRegistrationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(request => new
        {
            request.AssociationRegistrationId,
            request.Status,
            request.RequestedAt
        })
            .HasDatabaseName("ix_association_registration_information_requests_registration_status_requested");
        builder.HasIndex(request => request.AssociationRegistrationId)
            .IsUnique()
            .HasFilter("status = 'OPEN'")
            .HasDatabaseName("ux_association_registration_information_requests_one_open");
    }
}
