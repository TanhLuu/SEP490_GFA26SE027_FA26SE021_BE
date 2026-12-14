using BizConnect.CommunityEvent.Domain.Surveys;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

public sealed class SurveyConfiguration : IEntityTypeConfiguration<Survey>
{
    public void Configure(EntityTypeBuilder<Survey> builder)
    {
        builder.ToTable("surveys");
        builder.ToTable("surveys", t =>
        {
            t.HasCheckConstraint("ck_survey_description_length", "description IS NULL OR length(description) <= 10000");
        });
        builder.HasKey(x => x.SurveyId);
        builder.Property(x => x.SurveyId).ValueGeneratedNever();
        builder.Property(x => x.SurveyId).HasColumnName("survey_id").HasColumnType("uuid");
        builder.Property(x => x.TenantId).HasColumnName("tenant_id").HasColumnType("uuid");
        builder.Property(x => x.Title).HasColumnName("title").HasMaxLength(250).IsRequired();
        builder.Property(x => x.Description).HasColumnName("description").HasColumnType("text");
        builder.Property(x => x.Status).HasConversion<string>().HasColumnName("status").HasMaxLength(20).IsRequired();
        builder.Property(x => x.AnonymousResponse).HasColumnName("anonymous_response").HasColumnType("boolean");
        builder.Property(x => x.OpensAt).HasColumnName("opens_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.ClosesAt).HasColumnName("closes_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.CancellationReason).HasColumnName("cancellation_reason").HasMaxLength(500);
        builder.Property(x => x.ReminderSentAt).HasColumnName("reminder_sent_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.CreatedByAccountId).HasColumnName("created_by_account_id").HasColumnType("uuid");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
        builder.ToTable("surveys", t => t.HasCheckConstraint("ck_surveys_status", "status IN ('DRAFT', 'OPEN', 'CLOSED', 'CANCELLED')"));
        builder.HasMany(x => x.Audiences).WithOne().HasForeignKey(x => x.SurveyId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Audiences).HasField("_audiences").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(x => x.Questions).WithOne().HasForeignKey(x => x.SurveyId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Questions).HasField("_questions").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAt }).HasDatabaseName("ix_surveys_tenant_status_created_at");
    }
}
