using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProtectPersonalData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Company_tax_id",
                schema: "public",
                table: "Company");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Company_phone_format",
                schema: "public",
                table: "Company");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Company_tax_format",
                schema: "public",
                table: "Company");

            migrationBuilder.AlterColumn<string>(
                name: "tax_id",
                schema: "public",
                table: "Company",
                type: "varchar(256)",
                maxLength: 256,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(50)",
                oldMaxLength: 50);

            migrationBuilder.AlterColumn<string>(
                name: "phone",
                schema: "public",
                table: "Company",
                type: "varchar(256)",
                maxLength: 256,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "varchar(50)",
                oldMaxLength: 50,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "email",
                schema: "public",
                table: "Company",
                type: "varchar(1024)",
                maxLength: 1024,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "varchar(320)",
                oldMaxLength: 320,
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "tax_id_index",
                schema: "public",
                table: "Company",
                type: "char(64)",
                fixedLength: true,
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Company_tax_id_index",
                schema: "public",
                table: "Company",
                column: "tax_id_index",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Company_tax_id_index",
                schema: "public",
                table: "Company");

            migrationBuilder.DropColumn(
                name: "tax_id_index",
                schema: "public",
                table: "Company");

            migrationBuilder.AlterColumn<string>(
                name: "tax_id",
                schema: "public",
                table: "Company",
                type: "varchar(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(256)",
                oldMaxLength: 256);

            migrationBuilder.AlterColumn<string>(
                name: "phone",
                schema: "public",
                table: "Company",
                type: "varchar(50)",
                maxLength: 50,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "varchar(256)",
                oldMaxLength: 256,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "email",
                schema: "public",
                table: "Company",
                type: "varchar(320)",
                maxLength: 320,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "varchar(1024)",
                oldMaxLength: 1024,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Company_tax_id",
                schema: "public",
                table: "Company",
                column: "tax_id",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Company_phone_format",
                schema: "public",
                table: "Company",
                sql: "phone IS NULL OR (length(phone) = 10 AND replace(replace(replace(replace(replace(replace(replace(replace(replace(replace(phone,'0',''),'1',''),'2',''),'3',''),'4',''),'5',''),'6',''),'7',''),'8',''),'9','') = '' AND phone LIKE '0%')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Company_tax_format",
                schema: "public",
                table: "Company",
                sql: "length(tax_id) = 10 AND replace(replace(replace(replace(replace(replace(replace(replace(replace(replace(tax_id,'0',''),'1',''),'2',''),'3',''),'4',''),'5',''),'6',''),'7',''),'8',''),'9','') = ''");
        }
    }
}
