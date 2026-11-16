using BizConnect.CommunityEvent.Domain.Surveys;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

public sealed class SurveyAudienceConfiguration : IEntityTypeConfiguration<SurveyAudience>
{
    public void Configure(EntityTypeBuilder<SurveyAudience> builder)
    {
        builder.ToTable("survey_audiences");
        builder.HasKey(x => x.SurveyAudienceId);
        builder.Property(x => x.SurveyAudienceId).ValueGeneratedNever();
        builder.Property(x => x.SurveyAudienceId).HasColumnName("survey_audience_id").HasColumnType("uuid");
        builder.Property(x => x.SurveyId).HasColumnName("survey_id").HasColumnType("uuid");
        builder.Property(x => x.AudienceType).HasConversion<string>().HasColumnName("audience_type").HasMaxLength(30).IsRequired();
        builder.Property(x => x.AudienceId).HasColumnName("audience_id").HasColumnType("uuid");
        builder.ToTable("survey_audiences", t => t.HasCheckConstraint("ck_survey_audience", "(audience_type = 'ALL_MEMBERS' AND audience_id IS NULL) OR (audience_type = 'MEMBERSHIP_PACKAGE' AND audience_id IS NOT NULL)"));
    }
}
