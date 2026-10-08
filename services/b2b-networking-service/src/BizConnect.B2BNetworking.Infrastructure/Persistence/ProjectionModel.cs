using BizConnect.B2BNetworking.Domain;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

public static class ProjectionModel
{
    public static void Configure(ModelBuilder model)
    {
        var company = model.Entity<CompanySearchProjection>();
        company.ToTable("CompanySearchProjection");
        company.HasKey(x => x.CompanyId);
        company.Property(x => x.DisplayName).HasMaxLength(255).IsRequired();
        company.Property(x => x.Description).HasColumnType("text");
        company.Property(x => x.LogoObjectKey).HasMaxLength(500);
        company.Property(x => x.ProfileVisibility).HasMaxLength(40).IsRequired();
        company.Property(x => x.Status).HasMaxLength(20).IsRequired();
        var industry = model.Entity<CompanyIndustryProjection>();
        industry.ToTable("CompanyIndustryProjection");
        industry.HasKey(x => new { x.CompanyId, x.IndustryId });
        industry.Property(x => x.IndustryName).HasMaxLength(200).IsRequired();
        var capability = model.Entity<CompanyCapabilityProjection>();
        capability.ToTable("CompanyCapabilityProjection");
        capability.HasKey(x => x.CapabilityId);
        capability.Property(x => x.Name).HasMaxLength(200).IsRequired();
        capability.Property(x => x.Description).HasColumnType("text").IsRequired();
        capability.Property(x => x.VisibilityLevel).HasMaxLength(40).IsRequired();
        capability.Property(x => x.Status).HasMaxLength(20).IsRequired();
        capability.HasIndex(x => x.CompanyId);
        capability.HasIndex(x => x.Status);
        var membership = model.Entity<CompanyMembershipProjection>();
        membership.ToTable("CompanyMembershipProjection");
        membership.HasKey(x => x.MembershipId);
        membership.Property(x => x.Status).HasMaxLength(30).IsRequired();
        membership.HasIndex(x => x.TenantId);
        membership.HasIndex(x => x.CompanyId);
        var inbox = model.Entity<InboxMessage>();
        inbox.ToTable("InboxMessage");
        inbox.HasKey(x => x.EventId);
        inbox.Property(x => x.EventType).HasMaxLength(150).IsRequired();
        inbox.Property(x => x.ProducerService).HasMaxLength(100).IsRequired();
        inbox.Property(x => x.AggregateType).HasMaxLength(100);
        inbox.Property(x => x.Payload).HasColumnType("jsonb").IsRequired();
        inbox.Property(x => x.Status).HasMaxLength(20).IsRequired();
        inbox.Property(x => x.RetryCount).HasDefaultValue(0);
        inbox.Property(x => x.LastError).HasColumnType("text");
        inbox.HasIndex(x => x.Status);
        inbox.HasIndex(x => x.ReceivedAt);
        var outbox = model.Entity<OutboxMessage>();
        outbox.ToTable("OutboxMessage");
        outbox.HasKey(x => x.EventId);
        outbox.Property(x => x.EventType).HasMaxLength(150).IsRequired();
        outbox.Property(x => x.AggregateType).HasMaxLength(100);
        outbox.Property(x => x.Payload).HasColumnType("jsonb").IsRequired();
        outbox.Property(x => x.Status).HasMaxLength(20).IsRequired();
        outbox.Property(x => x.RetryCount).HasDefaultValue(0);
        outbox.Property(x => x.LastError).HasColumnType("text");
        outbox.HasIndex(x => x.Status);
        outbox.HasIndex(x => x.OccurredAt);
        foreach (var entity in model.Model.GetEntityTypes())
            foreach (var property in entity.GetProperties())
            {
                var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
                if (type == typeof(Guid)) property.SetColumnType("uuid");
                if (type == typeof(DateTimeOffset)) property.SetColumnType("timestamp with time zone");
                if (type == typeof(long)) property.SetColumnType("bigint");
            }
    }
}
