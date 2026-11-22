using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MembershipPackagesCompatibility : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""

ALTER TABLE "MetricSnapshot" DROP CONSTRAINT ck_snapshot_dimension;
UPDATE "MetricSnapshot" SET dimension_type='PACKAGE' WHERE dimension_type='TIER';
ALTER TABLE "MetricSnapshot" ADD CONSTRAINT ck_snapshot_dimension CHECK (dimension_type IN ('NONE','PACKAGE','INDUSTRY','UNIT','EVENT_TYPE','OTHER') AND ((dimension_type='NONE' AND dimension_id IS NULL) OR (dimension_type<>'NONE' AND dimension_id IS NOT NULL)));

""");

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
            => throw new NotSupportedException("Membership package data requires an explicit backup and compatibility conversion before downgrade.");
    }
}
