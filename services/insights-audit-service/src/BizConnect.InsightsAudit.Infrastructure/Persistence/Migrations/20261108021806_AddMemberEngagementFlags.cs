using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMemberEngagementFlags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "engagement_evaluations",
                columns: table => new
                {
                    evaluation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    period_date = table.Column<DateOnly>(type: "date", nullable: false),
                    window_start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    window_end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    evaluated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    model_version = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    algorithm = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    model_json = table.Column<string>(type: "jsonb", nullable: true),
                    members = table.Column<int>(type: "integer", nullable: false),
                    needs_attention = table.Column<int>(type: "integer", nullable: false),
                    insufficient_data = table.Column<int>(type: "integer", nullable: false),
                    skipped = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_engagement_evaluations", x => x.evaluation_id);
                    table.CheckConstraint("ck_engagement_evaluations_counts", "members >= 0 AND needs_attention >= 0 AND insufficient_data >= 0 AND skipped >= 0 AND needs_attention + insufficient_data <= members");
                    table.CheckConstraint("ck_engagement_evaluations_model", "(model_version IS NULL AND algorithm IS NULL AND model_json IS NULL) OR (model_version IS NOT NULL AND algorithm IN ('logistic_regression','random_forest') AND jsonb_typeof(model_json) = 'object')");
                    table.CheckConstraint("ck_engagement_evaluations_window", "window_start < window_end");
                });

            migrationBuilder.CreateTable(
                name: "member_engagement_flags",
                columns: table => new
                {
                    flag_id = table.Column<Guid>(type: "uuid", nullable: false),
                    evaluation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    membership_id = table.Column<Guid>(type: "uuid", nullable: false),
                    period_date = table.Column<DateOnly>(type: "date", nullable: false),
                    classification = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    probability = table.Column<decimal>(type: "numeric(5,4)", precision: 5, scale: 4, nullable: true),
                    features_json = table.Column<string>(type: "jsonb", nullable: false),
                    reasons_json = table.Column<string>(type: "jsonb", nullable: false),
                    evaluated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    alerted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_member_engagement_flags", x => x.flag_id);
                    table.CheckConstraint("ck_member_engagement_flags_classification", "classification IN ('NEEDS_ATTENTION','NORMAL','INSUFFICIENT_DATA')");
                    table.CheckConstraint("ck_member_engagement_flags_insufficient", "classification <> 'INSUFFICIENT_DATA' OR probability IS NULL");
                    table.CheckConstraint("ck_member_engagement_flags_json", "jsonb_typeof(features_json) = 'object' AND jsonb_typeof(reasons_json) = 'array' AND octet_length(features_json::text) <= 4096 AND octet_length(reasons_json::text) <= 4096");
                    table.CheckConstraint("ck_member_engagement_flags_probability", "probability IS NULL OR (probability >= 0 AND probability <= 1)");
                    table.ForeignKey(
                        name: "FK_member_engagement_flags_engagement_evaluations_evaluation_id",
                        column: x => x.evaluation_id,
                        principalTable: "engagement_evaluations",
                        principalColumn: "evaluation_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_engagement_evaluations_tenant_id_period_date",
                table: "engagement_evaluations",
                columns: new[] { "tenant_id", "period_date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_member_engagement_flags_evaluation_id",
                table: "member_engagement_flags",
                column: "evaluation_id");

            migrationBuilder.CreateIndex(
                name: "IX_member_engagement_flags_tenant_id_company_id_period_date",
                table: "member_engagement_flags",
                columns: new[] { "tenant_id", "company_id", "period_date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_member_engagement_flags_tenant_id_period_date_classification",
                table: "member_engagement_flags",
                columns: new[] { "tenant_id", "period_date", "classification" });

            // Same association isolation as every other tenant table (EnableTenantRowSecurity).
            foreach (var table in new[] { "engagement_evaluations", "member_engagement_flags" })
            {
                const string predicate = "coalesce(current_setting('app.tenant_scope', true), '') <> 'tenant' OR tenant_id = nullif(current_setting('app.tenant_id', true), '')::uuid";
                migrationBuilder.Sql($"ALTER TABLE {table} ENABLE ROW LEVEL SECURITY;");
                migrationBuilder.Sql($"ALTER TABLE {table} FORCE ROW LEVEL SECURITY;");
                migrationBuilder.Sql($"CREATE POLICY bizconnect_tenant_isolation ON {table} USING ({predicate}) WITH CHECK ({predicate});");
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "member_engagement_flags");

            migrationBuilder.DropTable(
                name: "engagement_evaluations");
        }
    }
}
