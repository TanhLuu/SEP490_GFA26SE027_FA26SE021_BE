using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HardenSurveyParticipation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM survey_audiences WHERE audience_type = 'COMPANY') THEN
                        RAISE EXCEPTION 'Review surveys targeting individual companies before applying this migration; audiences will not be widened automatically.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM surveys s JOIN survey_responses r USING(survey_id)
                        WHERE s.anonymous_response AND s.status = 'OPEN') THEN
                        RAISE EXCEPTION 'Close legacy anonymous surveys with responses before migration; anonymous participation cannot be reconstructed.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM survey_answers a JOIN survey_questions q USING(question_id)
                        WHERE q.question_type = 'RATING' AND
                        (a.number_value IS NULL OR a.number_value < 1 OR a.number_value > 5 OR trunc(a.number_value) <> a.number_value)) THEN
                        RAISE EXCEPTION 'Review legacy ratings outside the integer scale 1-5 before migration.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "ck_survey_audience",
                table: "survey_audiences");

            migrationBuilder.CreateTable(
                name: "survey_participations",
                columns: table => new
                {
                    survey_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_survey_participations", x => new { x.survey_id, x.company_id });
                    table.ForeignKey(
                        name: "FK_survey_participations_surveys_survey_id",
                        column: x => x.survey_id,
                        principalTable: "surveys",
                        principalColumn: "survey_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_survey_audience",
                table: "survey_audiences",
                sql: "(audience_type = 'ALL_MEMBERS' AND audience_id IS NULL) OR (audience_type = 'MEMBERSHIP_PACKAGE' AND audience_id IS NOT NULL)");
            migrationBuilder.Sql("""
                INSERT INTO survey_participations(survey_id, company_id)
                SELECT DISTINCT survey_id, company_id FROM survey_responses WHERE company_id IS NOT NULL;

                CREATE FUNCTION enforce_survey_rating() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM survey_questions WHERE question_id = NEW.question_id AND question_type = 'RATING')
                        AND (NEW.number_value IS NULL OR NEW.number_value < 1 OR NEW.number_value > 5 OR trunc(NEW.number_value) <> NEW.number_value) THEN
                        RAISE EXCEPTION 'Rating must be an integer from 1 to 5' USING ERRCODE = '23514';
                    END IF;
                    RETURN NEW;
                END $$;
                CREATE TRIGGER ck_survey_rating BEFORE INSERT OR UPDATE ON survey_answers
                    FOR EACH ROW EXECUTE FUNCTION enforce_survey_rating();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER ck_survey_rating ON survey_answers; DROP FUNCTION enforce_survey_rating();");
            migrationBuilder.DropTable(
                name: "survey_participations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_survey_audience",
                table: "survey_audiences");

            migrationBuilder.AddCheckConstraint(
                name: "ck_survey_audience",
                table: "survey_audiences",
                sql: "(audience_type = 'ALL_MEMBERS' AND audience_id IS NULL) OR (audience_type IN ('MEMBERSHIP_PACKAGE', 'COMPANY') AND audience_id IS NOT NULL)");
        }
    }
}
