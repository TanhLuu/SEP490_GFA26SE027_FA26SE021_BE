using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveSavedPostsAndPostPolicy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BusinessPostPolicy");

            migrationBuilder.DropTable(
                name: "SavedPost");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BusinessPostPolicy",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    DefaultLifetimeDays = table.Column<int>(type: "integer", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedByAccountId = table.Column<Guid>(type: "uuid", nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessPostPolicy", x => x.Id);
                    table.CheckConstraint("CK_BusinessPostPolicy_Value", "\"Id\" = 1 AND \"DefaultLifetimeDays\" BETWEEN 1 AND 365");
                });

            migrationBuilder.CreateTable(
                name: "SavedPost",
                columns: table => new
                {
                    SavedPostId = table.Column<Guid>(type: "uuid", nullable: false),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessNeedId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    SavedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SavedPost", x => x.SavedPostId);
                    table.ForeignKey(
                        name: "FK_SavedPost_BusinessNeed_BusinessNeedId",
                        column: x => x.BusinessNeedId,
                        principalTable: "BusinessNeed",
                        principalColumn: "BusinessNeedId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SavedPost_AccountId_CompanyId_BusinessNeedId",
                table: "SavedPost",
                columns: new[] { "AccountId", "CompanyId", "BusinessNeedId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SavedPost_BusinessNeedId",
                table: "SavedPost",
                column: "BusinessNeedId");
        }
    }
}
