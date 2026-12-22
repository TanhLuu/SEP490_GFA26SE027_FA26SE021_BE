using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <summary>A tax ID is held from submission until cancellation, no longer by a draft. Existing drafts stop holding theirs;
    /// nothing else about any row changes. Reverting stops, with nothing lost, while two uncancelled companies carry one tax ID.</summary>
    public partial class ReserveTaxIdOnSubmission : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Company_tax_id_index",
                schema: "public",
                table: "Company");

            migrationBuilder.AddColumn<bool>(
                name: "tax_id_reserved",
                schema: "public",
                table: "Company",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.Sql("""
                UPDATE public."Company" c SET tax_id_reserved = false
                WHERE c.registration_cancelled_at IS NOT NULL
                   OR c.verified_at IS NULL AND EXISTS (SELECT 1 FROM public."BusinessRegistration" r WHERE r.company_id = c.company_id AND r.status = 'DRAFT');
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Company_tax_id_index",
                schema: "public",
                table: "Company",
                column: "tax_id_index",
                unique: true,
                filter: "tax_id_reserved");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Company_tax_id_index",
                schema: "public",
                table: "Company");

            migrationBuilder.DropColumn(
                name: "tax_id_reserved",
                schema: "public",
                table: "Company");

            migrationBuilder.CreateIndex(
                name: "IX_Company_tax_id_index",
                schema: "public",
                table: "Company",
                column: "tax_id_index",
                unique: true,
                filter: "registration_cancelled_at IS NULL");
        }
    }
}
