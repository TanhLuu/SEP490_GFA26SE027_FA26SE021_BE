using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemovePlanVersionCurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Never silently reinterpret a historical non-VND price as VND.
            if (ActiveProvider == "Npgsql.EntityFrameworkCore.PostgreSQL")
            {
                migrationBuilder.Sql("""
                    DO $$
                    BEGIN
                        IF EXISTS (SELECT 1 FROM plan_versions WHERE currency IS DISTINCT FROM 'VND') THEN
                            RAISE EXCEPTION 'Cannot remove plan currency while non-VND plan versions exist.';
                        END IF;
                    END $$;
                    """);
            }

            migrationBuilder.DropColumn(
                name: "currency",
                table: "plan_versions");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "currency",
                table: "plan_versions",
                type: "character(3)",
                fixedLength: true,
                maxLength: 3,
                nullable: false,
                defaultValue: "VND");
        }
    }
}
