using BizConnect.CommunityEvent.Domain.Surveys;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

public sealed class SurveyAnswerOptionConfiguration : IEntityTypeConfiguration<SurveyAnswerOption>
{
    public void Configure(EntityTypeBuilder<SurveyAnswerOption> builder)
    {
        builder.ToTable("survey_answer_options");
        builder.Property(x => x.AnswerId).HasColumnName("answer_id").HasColumnType("uuid");
        builder.Property(x => x.OptionId).HasColumnName("option_id").HasColumnType("uuid");
        builder.HasKey(x => new { x.AnswerId, x.OptionId });
        builder.HasOne<SurveyOption>().WithMany().HasForeignKey(x => x.OptionId).OnDelete(DeleteBehavior.Restrict);
    }
}
