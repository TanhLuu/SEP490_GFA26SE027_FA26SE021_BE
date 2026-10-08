using BizConnect.B2BNetworking.Domain;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

public static class TradeOpportunityModel
{
    public static void Configure(ModelBuilder model)
    {
        var opportunity = model.Entity<TradeOpportunity>();
        opportunity.ToTable("TradeOpportunity");
        opportunity.HasKey(x => x.TradeOpportunityId);
        opportunity.Property(x => x.Title).HasMaxLength(250).IsRequired();
        opportunity.Property(x => x.Description).HasColumnType("text").IsRequired();
        opportunity.Property(x => x.SourceType).HasMaxLength(40).IsRequired();
        opportunity.Property(x => x.ExternalPartyName).HasMaxLength(255);
        opportunity.Property(x => x.Visibility).HasMaxLength(30).IsRequired();
        opportunity.Property(x => x.Status).HasMaxLength(20).IsRequired();
        opportunity.Ignore(x => x.Details);
        var requirement = model.Entity<TradeOpportunityRequirement>();
        requirement.ToTable("TradeOpportunityRequirement");
        requirement.HasKey(x => x.RequirementId);
        requirement.Property(x => x.RequirementType).HasMaxLength(40).IsRequired();
        requirement.Property(x => x.RequirementText).HasColumnType("text").IsRequired();
        requirement.Property(x => x.IsMandatory).HasDefaultValue(false);
        requirement.Ignore(x => x.Details);
        opportunity.HasMany(x => x.Requirements).WithOne().HasForeignKey(x => x.TradeOpportunityId).OnDelete(DeleteBehavior.Restrict);
        var invitation = model.Entity<OpportunityInvitation>();
        invitation.ToTable("OpportunityInvitation");
        invitation.HasKey(x => x.OpportunityInvitationId);
        invitation.Property(x => x.Status).HasMaxLength(20).IsRequired();
        invitation.HasIndex(x => new { x.TradeOpportunityId, x.CompanyId }).IsUnique();
        invitation.HasOne<TradeOpportunity>().WithMany().HasForeignKey(x => x.TradeOpportunityId).OnDelete(DeleteBehavior.Restrict);
        var saved = model.Entity<SavedOpportunity>();
        saved.ToTable("SavedOpportunity");
        saved.HasKey(x => x.SavedOpportunityId);
        saved.Property(x => x.ObjectType).HasMaxLength(30).IsRequired();
        saved.HasIndex(x => new { x.AccountId, x.CompanyId, x.ObjectType, x.ObjectId }).IsUnique();
        foreach (var entity in new[] { opportunity.Metadata, requirement.Metadata, invitation.Metadata, saved.Metadata })
            foreach (var property in entity.GetProperties())
            {
                var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
                if (type == typeof(Guid)) property.SetColumnType("uuid");
                if (type == typeof(DateTimeOffset)) property.SetColumnType("timestamp with time zone");
            }
    }
}
