using BizConnect.CommunityEvent.Domain.Surveys;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

public sealed class SurveyAnswerConfiguration : IEntityTypeConfiguration<SurveyAnswer>
{
    public void Configure(EntityTypeBuilder<SurveyAnswer> builder)
    {
        builder.ToTable("survey_answers");
        builder.HasKey(x => x.AnswerId);
        builder.Property(x => x.AnswerId).ValueGeneratedNever();
        builder.Property(x => x.AnswerId).HasColumnName("answer_id").HasColumnType("uuid");
        builder.Property(x => x.ResponseId).HasColumnName("response_id").HasColumnType("uuid");
        builder.Property(x => x.QuestionId).HasColumnName("question_id").HasColumnType("uuid");
        builder.Property(x => x.TextValue).HasColumnName("text_value").HasColumnType("text");
        builder.Property(x => x.NumberValue).HasColumnName("number_value").HasColumnType("numeric(20,4)");
        builder.Property(x => x.NumberValue).HasPrecision(20, 4);
        builder.HasOne<SurveyQuestion>().WithMany().HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Options).WithOne().HasForeignKey(x => x.AnswerId).OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(x => x.Options).HasField("_options").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasIndex(x => new { x.ResponseId, x.QuestionId }).IsUnique().HasDatabaseName("ux_survey_answers_response_question");
    }
}
