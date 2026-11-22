using BizConnect.CommunityEvent.Domain.Surveys;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

public sealed class SurveyOptionConfiguration : IEntityTypeConfiguration<SurveyOption>
{
    public void Configure(EntityTypeBuilder<SurveyOption> builder)
    {
        builder.ToTable("survey_options");
        builder.HasKey(x => x.OptionId);
        builder.Property(x => x.OptionId).ValueGeneratedNever();
        builder.Property(x => x.OptionId).HasColumnName("option_id").HasColumnType("uuid");
        builder.Property(x => x.QuestionId).HasColumnName("question_id").HasColumnType("uuid");
        builder.Property(x => x.OptionText).HasColumnName("option_text").HasMaxLength(500).IsRequired();
        builder.Property(x => x.SortOrder).HasColumnName("sort_order").HasColumnType("integer");
    }
}
