using BizConnect.CommunityEvent.Domain.Surveys;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

public sealed class SurveyQuestionConfiguration : IEntityTypeConfiguration<SurveyQuestion>
{
    public void Configure(EntityTypeBuilder<SurveyQuestion> builder)
    {
        builder.ToTable("survey_questions");
        builder.HasKey(x => x.QuestionId);
        builder.Property(x => x.QuestionId).ValueGeneratedNever();
        builder.Property(x => x.QuestionId).HasColumnName("question_id").HasColumnType("uuid");
        builder.Property(x => x.SurveyId).HasColumnName("survey_id").HasColumnType("uuid");
        builder.Property(x => x.QuestionText).HasColumnName("question_text").HasColumnType("text").IsRequired();
        builder.Property(x => x.QuestionType).HasConversion<string>().HasColumnName("question_type").HasMaxLength(20).IsRequired();
        builder.Property(x => x.IsRequired).HasColumnName("is_required").HasColumnType("boolean");
        builder.Property(x => x.SortOrder).HasColumnName("sort_order").HasColumnType("integer");
        builder.ToTable("survey_questions", t => t.HasCheckConstraint("ck_survey_question_type", "question_type IN ('SINGLE_CHOICE', 'MULTIPLE_CHOICE', 'TEXT', 'RATING', 'NUMBER')"));
        builder.HasMany(x => x.Options).WithOne().HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Options).HasField("_options").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
