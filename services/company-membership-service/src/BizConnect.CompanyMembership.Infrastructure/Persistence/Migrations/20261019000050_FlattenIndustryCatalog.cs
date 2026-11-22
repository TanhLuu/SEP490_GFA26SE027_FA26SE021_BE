using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FlattenIndustryCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Industry_Industry_parent_industry_id",
                table: "Industry");

            migrationBuilder.DropIndex(
                name: "IX_Industry_parent_industry_id",
                table: "Industry");

            migrationBuilder.DropColumn(
                name: "parent_industry_id",
                table: "Industry");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "parent_industry_id",
                table: "Industry",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Industry_parent_industry_id",
                table: "Industry",
                column: "parent_industry_id");

            migrationBuilder.AddForeignKey(
                name: "FK_Industry_Industry_parent_industry_id",
                table: "Industry",
                column: "parent_industry_id",
                principalTable: "Industry",
                principalColumn: "industry_id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
