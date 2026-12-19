using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations;

public partial class SingleRenewalClassifier : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            DO $$ BEGIN
                IF EXISTS (SELECT FROM engagement_evaluations WHERE
                    model_version IS DISTINCT FROM (model_json->>'modelVersion')
                    OR algorithm IS DISTINCT FROM (model_json->>'algorithm')) THEN
                    RAISE EXCEPTION 'Inconsistent engagement snapshot';
                END IF;
            END $$;
            ALTER TABLE engagement_evaluations DROP CONSTRAINT ck_engagement_evaluations_model,
                DROP COLUMN algorithm, DROP COLUMN model_version,
                ADD CONSTRAINT ck_engagement_evaluations_model CHECK (model_json IS NULL OR COALESCE(jsonb_typeof(model_json) = 'object' AND length(model_json->>'modelVersion') BETWEEN 1 AND 64, false));
            """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            ALTER TABLE engagement_evaluations DROP CONSTRAINT ck_engagement_evaluations_model,
                ADD COLUMN algorithm varchar(32), ADD COLUMN model_version varchar(64);
            UPDATE engagement_evaluations SET algorithm = model_json->>'algorithm', model_version = model_json->>'modelVersion';
            ALTER TABLE engagement_evaluations ADD CONSTRAINT ck_engagement_evaluations_model CHECK ((model_version IS NULL AND algorithm IS NULL AND model_json IS NULL) OR (model_version IS NOT NULL AND algorithm IN ('logistic_regression','random_forest') AND jsonb_typeof(model_json) = 'object'));
            """);
}
